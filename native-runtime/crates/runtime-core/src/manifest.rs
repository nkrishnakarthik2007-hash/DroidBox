//! Read-only Android binary XML (AXML) manifest reader.
//! Supports the string pool and root <manifest> attributes needed for APK
//! identification. It does not resolve Android resource references.

const RES_XML_TYPE: u16 = 0x0003;
const RES_STRING_POOL_TYPE: u16 = 0x0001;
const RES_XML_START_ELEMENT_TYPE: u16 = 0x0102;
const UTF8_FLAG: u32 = 0x0000_0100;
const NO_INDEX: u32 = u32::MAX;

#[derive(Debug, Clone, PartialEq, Eq)]
pub enum ManifestError {
    TooSmall,
    InvalidXmlHeader,
    InvalidChunk(&'static str),
    MissingStringPool,
    InvalidStringIndex(u32),
    InvalidStringEncoding,
    MissingManifestElement,
    MissingPackageName,
    InvalidAttribute(&'static str),
    SizeOverflow,
}

impl std::fmt::Display for ManifestError {
    fn fmt(&self, f: &mut std::fmt::Formatter<'_>) -> std::fmt::Result {
        write!(f, "{self:?}")
    }
}
impl std::error::Error for ManifestError {}

#[derive(Debug, Clone, PartialEq, Eq, Default)]
pub struct ManifestInfo {
    pub package_name: String,
    pub version_code: Option<u32>,
    pub version_name: Option<String>,
}

fn u16_at(b: &[u8], p: usize) -> Result<u16, ManifestError> {
    let s = b.get(p..p.checked_add(2).ok_or(ManifestError::SizeOverflow)?)
        .ok_or(ManifestError::TooSmall)?;
    Ok(u16::from_le_bytes([s[0], s[1]]))
}
fn u32_at(b: &[u8], p: usize) -> Result<u32, ManifestError> {
    let s = b.get(p..p.checked_add(4).ok_or(ManifestError::SizeOverflow)?)
        .ok_or(ManifestError::TooSmall)?;
    Ok(u32::from_le_bytes([s[0], s[1], s[2], s[3]]))
}

fn length8(b: &[u8], p: &mut usize, end: usize) -> Result<usize, ManifestError> {
    let first = *b.get(*p).filter(|_| *p < end).ok_or(ManifestError::InvalidStringEncoding)?;
    *p += 1;
    if first & 0x80 == 0 { return Ok(first as usize); }
    let second = *b.get(*p).filter(|_| *p < end).ok_or(ManifestError::InvalidStringEncoding)?;
    *p += 1;
    Ok((((first & 0x7f) as usize) << 8) | second as usize)
}
fn length16(b: &[u8], p: &mut usize, end: usize) -> Result<usize, ManifestError> {
    let first = u16_at(b, *p)?;
    if *p + 2 > end { return Err(ManifestError::InvalidStringEncoding); }
    *p += 2;
    if first & 0x8000 == 0 { return Ok(first as usize); }
    let second = u16_at(b, *p)?;
    if *p + 2 > end { return Err(ManifestError::InvalidStringEncoding); }
    *p += 2;
    Ok((((first & 0x7fff) as usize) << 16) | second as usize)
}

struct StringPool {
    values: Vec<String>,
}
impl StringPool {
    fn parse(b: &[u8], start: usize, size: usize, header_size: usize) -> Result<Self, ManifestError> {
        if header_size < 28 || size < header_size { return Err(ManifestError::InvalidChunk("string pool header")); }
        let end = start.checked_add(size).ok_or(ManifestError::SizeOverflow)?;
        let count = u32_at(b, start + 8)? as usize;
        let flags = u32_at(b, start + 16)?;
        let strings_start = u32_at(b, start + 20)? as usize;
        if count > 1_000_000 { return Err(ManifestError::InvalidChunk("string count limit")); }
        let offsets_end = start.checked_add(header_size)
            .and_then(|v| v.checked_add(count.checked_mul(4)?))
            .ok_or(ManifestError::SizeOverflow)?;
        if offsets_end > end || strings_start >= size { return Err(ManifestError::InvalidChunk("string offsets")); }
        let utf8 = flags & UTF8_FLAG != 0;
        let mut values = Vec::with_capacity(count);
        for i in 0..count {
            let off = u32_at(b, start + header_size + i * 4)? as usize;
            let mut p = start.checked_add(strings_start).and_then(|v| v.checked_add(off))
                .ok_or(ManifestError::SizeOverflow)?;
            if p >= end { return Err(ManifestError::InvalidStringEncoding); }
            let value = if utf8 {
                let _utf16_len = length8(b, &mut p, end)?;
                let byte_len = length8(b, &mut p, end)?;
                let finish = p.checked_add(byte_len).ok_or(ManifestError::SizeOverflow)?;
                if finish >= end || b[finish] != 0 {
                    return Err(ManifestError::InvalidStringEncoding);
                }
                let text = std::str::from_utf8(&b[p..finish])
                    .map_err(|_| ManifestError::InvalidStringEncoding)?;
                text.to_owned()
            } else {
                let units = length16(b, &mut p, end)?;
                let byte_len = units.checked_mul(2).ok_or(ManifestError::SizeOverflow)?;
                let finish = p.checked_add(byte_len).ok_or(ManifestError::SizeOverflow)?;
                if finish + 2 > end || u16_at(b, finish)? != 0 {
                    return Err(ManifestError::InvalidStringEncoding);
                }
                let mut words = Vec::with_capacity(units);
                for at in (p..finish).step_by(2) {
                    words.push(u16_at(b, at)?);
                }
                String::from_utf16(&words).map_err(|_| ManifestError::InvalidStringEncoding)?
            };
            values.push(value);
        }
        Ok(Self { values })
    }
    fn get(&self, index: u32) -> Result<&str, ManifestError> {
        self.values
            .get(index as usize)
            .map(String::as_str)
            .ok_or(ManifestError::InvalidStringIndex(index))
    }
}

/// Extract basic identity fields from a compiled AndroidManifest.xml.
pub fn parse_binary_manifest(bytes: &[u8]) -> Result<ManifestInfo, ManifestError> {
    if bytes.len() < 8 {
        return Err(ManifestError::TooSmall);
    }
    if u16_at(bytes, 0)? != RES_XML_TYPE || u16_at(bytes, 2)? < 8 {
        return Err(ManifestError::InvalidXmlHeader);
    }
    let declared = u32_at(bytes, 4)? as usize;
    if declared != bytes.len() {
        return Err(ManifestError::InvalidXmlHeader);
    }

    let mut pool: Option<StringPool> = None;
    let mut cursor = u16_at(bytes, 2)? as usize;
    let mut result: Option<ManifestInfo> = None;
    while cursor < bytes.len() {
        if cursor + 8 > bytes.len() {
            return Err(ManifestError::InvalidChunk("truncated header"));
        }
        let kind = u16_at(bytes, cursor)?;
        let header_size = u16_at(bytes, cursor + 2)? as usize;
        let chunk_size = u32_at(bytes, cursor + 4)? as usize;
        let end = cursor
            .checked_add(chunk_size)
            .ok_or(ManifestError::SizeOverflow)?;
        if header_size < 8 || chunk_size < header_size || end > bytes.len() {
            return Err(ManifestError::InvalidChunk("chunk bounds"));
        }
        if kind == RES_STRING_POOL_TYPE {
            pool = Some(StringPool::parse(bytes, cursor, chunk_size, header_size)?);
        } else if kind == RES_XML_START_ELEMENT_TYPE {
            let strings = pool.as_ref().ok_or(ManifestError::MissingStringPool)?;
            if header_size < 16 || chunk_size < 36 {
                return Err(ManifestError::InvalidChunk("start element"));
            }
            let element_name = strings.get(u32_at(bytes, cursor + 20)?)?;
            if element_name == "manifest" && result.is_none() {
                let attr_start = u16_at(bytes, cursor + 24)? as usize;
                let attr_size = u16_at(bytes, cursor + 26)? as usize;
                let attr_count = u16_at(bytes, cursor + 28)? as usize;
                if attr_size < 20 || attr_count > 4096 {
                    return Err(ManifestError::InvalidChunk("attribute table"));
                }
                let base = cursor
                    .checked_add(16)
                    .and_then(|v| v.checked_add(attr_start))
                    .ok_or(ManifestError::SizeOverflow)?;
                let table_end = base
                    .checked_add(
                        attr_count
                            .checked_mul(attr_size)
                            .ok_or(ManifestError::SizeOverflow)?,
                    )
                    .ok_or(ManifestError::SizeOverflow)?;
                if base < cursor + header_size || table_end > end {
                    return Err(ManifestError::InvalidChunk("attribute bounds"));
                }
                let mut info = ManifestInfo::default();
                for i in 0..attr_count {
                    let a = base + i * attr_size;
                    let name = strings.get(u32_at(bytes, a + 4)?)?;
                    let raw = u32_at(bytes, a + 8)?;
                    let value_type = *bytes.get(a + 15).ok_or(ManifestError::TooSmall)?;
                    let data = u32_at(bytes, a + 16)?;
                    let value = if raw != NO_INDEX {
                        Some(strings.get(raw)?.to_owned())
                    } else if value_type == 0x03 {
                        Some(strings.get(data)?.to_owned())
                    } else {
                        None
                    };
                    match name {
                        "package" => {
                            info.package_name =
                                value.ok_or(ManifestError::InvalidAttribute("package"))?
                        }
                        "versionName" => info.version_name = value,
                        "versionCode" if value_type == 0x10 || value_type == 0x11 => {
                            info.version_code = Some(data)
                        }
                        _ => {}
                    }
                }
                if info.package_name.is_empty() {
                    return Err(ManifestError::MissingPackageName);
                }
                result = Some(info);
            }
        }
        cursor = end;
    }
    result.ok_or(ManifestError::MissingManifestElement)
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn rejects_short_input() {
        assert_eq!(parse_binary_manifest(&[0; 4]), Err(ManifestError::TooSmall));
    }

    #[test]
    fn rejects_wrong_xml_chunk_type() {
        let mut b = vec![0; 8];
        b[0..2].copy_from_slice(&0x0001_u16.to_le_bytes());
        b[2..4].copy_from_slice(&8_u16.to_le_bytes());
        b[4..8].copy_from_slice(&8_u32.to_le_bytes());
        assert_eq!(
            parse_binary_manifest(&b),
            Err(ManifestError::InvalidXmlHeader)
        );
    }

    #[test]
    fn rejects_mismatched_document_size() {
        let mut b = vec![0; 8];
        b[0..2].copy_from_slice(&RES_XML_TYPE.to_le_bytes());
        b[2..4].copy_from_slice(&8_u16.to_le_bytes());
        b[4..8].copy_from_slice(&9_u32.to_le_bytes());
        assert_eq!(parse_binary_manifest(&b), Err(ManifestError::InvalidXmlHeader));
    }
}
