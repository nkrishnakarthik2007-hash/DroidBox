//! Defensive parser for the fixed 0x70-byte Dalvik Executable header.
//! This validates structural metadata only; it does not interpret instructions.

const HEADER_SIZE: usize = 0x70;
const ENDIAN_CONSTANT: u32 = 0x1234_5678;
const REVERSE_ENDIAN_CONSTANT: u32 = 0x7856_3412;

#[derive(Debug, Clone, PartialEq, Eq)]
pub enum DexError {
    TooSmall,
    InvalidMagic,
    UnsupportedVersion([u8; 3]),
    InvalidHeaderSize(u32),
    InvalidEndianTag(u32),
    DeclaredFileSizeMismatch { declared: u32, actual: usize },
    InvalidSection { name: &'static str, size: u32, offset: u32 },
    SectionOutOfBounds(&'static str),
    SizeOverflow,
}

impl std::fmt::Display for DexError {
    fn fmt(&self, f: &mut std::fmt::Formatter<'_>) -> std::fmt::Result {
        write!(f, "{self:?}")
    }
}
impl std::error::Error for DexError {}

#[derive(Debug, Clone, PartialEq, Eq)]
pub struct DexHeader {
    pub version: String,
    pub checksum: u32,
    pub file_size: u32,
    pub header_size: u32,
    pub endian_tag: u32,
    pub link_size: u32,
    pub link_offset: u32,
    pub map_offset: u32,
    pub string_ids_size: u32,
    pub string_ids_offset: u32,
    pub type_ids_size: u32,
    pub type_ids_offset: u32,
    pub proto_ids_size: u32,
    pub proto_ids_offset: u32,
    pub field_ids_size: u32,
    pub field_ids_offset: u32,
    pub method_ids_size: u32,
    pub method_ids_offset: u32,
    pub class_defs_size: u32,
    pub class_defs_offset: u32,
    pub data_size: u32,
    pub data_offset: u32,
}

fn read_u32(bytes: &[u8], offset: usize) -> Result<u32, DexError> {
    let slice = bytes.get(offset..offset + 4).ok_or(DexError::TooSmall)?;
    Ok(u32::from_le_bytes([slice[0], slice[1], slice[2], slice[3]]))
}

fn validate_section(
    name: &'static str,
    size: u32,
    offset: u32,
    item_size: u32,
    file_size: u32,
) -> Result<(), DexError> {
    if size == 0 {
        if offset != 0 {
            return Err(DexError::InvalidSection { name, size, offset });
        }
        return Ok(());
    }
    if offset == 0 || offset < HEADER_SIZE as u32 || offset % 4 != 0 {
        return Err(DexError::InvalidSection { name, size, offset });
    }
    let bytes = size.checked_mul(item_size).ok_or(DexError::SizeOverflow)?;
    let end = offset.checked_add(bytes).ok_or(DexError::SizeOverflow)?;
    if end > file_size {
        return Err(DexError::SectionOutOfBounds(name));
    }
    Ok(())
}

/// Parse and validate a standard little-endian DEX header.
pub fn parse_dex_header(bytes: &[u8]) -> Result<DexHeader, DexError> {
    if bytes.len() < HEADER_SIZE {
        return Err(DexError::TooSmall);
    }
    if &bytes[0..4] != b"dex\n" || bytes[7] != 0 {
        return Err(DexError::InvalidMagic);
    }
    let version_bytes = [bytes[4], bytes[5], bytes[6]];
    let version = std::str::from_utf8(&version_bytes)
        .map_err(|_| DexError::UnsupportedVersion(version_bytes))?;
    if !matches!(version, "035" | "037" | "038" | "039" | "040" | "041") {
        return Err(DexError::UnsupportedVersion(version_bytes));
    }

    let checksum = read_u32(bytes, 8)?;
    let file_size = read_u32(bytes, 32)?;
    let header_size = read_u32(bytes, 36)?;
    let endian_tag = read_u32(bytes, 40)?;
    if header_size != HEADER_SIZE as u32 {
        return Err(DexError::InvalidHeaderSize(header_size));
    }
    if endian_tag != ENDIAN_CONSTANT {
        if endian_tag == REVERSE_ENDIAN_CONSTANT {
            return Err(DexError::InvalidEndianTag(endian_tag));
        }
        return Err(DexError::InvalidEndianTag(endian_tag));
    }
    if file_size as usize != bytes.len() {
        return Err(DexError::DeclaredFileSizeMismatch {
            declared: file_size,
            actual: bytes.len(),
        });
    }

    let link_size = read_u32(bytes, 44)?;
    let link_offset = read_u32(bytes, 48)?;
    let map_offset = read_u32(bytes, 52)?;
    let string_ids_size = read_u32(bytes, 56)?;
    let string_ids_offset = read_u32(bytes, 60)?;
    let type_ids_size = read_u32(bytes, 64)?;
    let type_ids_offset = read_u32(bytes, 68)?;
    let proto_ids_size = read_u32(bytes, 72)?;
    let proto_ids_offset = read_u32(bytes, 76)?;
    let field_ids_size = read_u32(bytes, 80)?;
    let field_ids_offset = read_u32(bytes, 84)?;
    let method_ids_size = read_u32(bytes, 88)?;
    let method_ids_offset = read_u32(bytes, 92)?;
    let class_defs_size = read_u32(bytes, 96)?;
    let class_defs_offset = read_u32(bytes, 100)?;
    let data_size = read_u32(bytes, 104)?;
    let data_offset = read_u32(bytes, 108)?;

    validate_section("link", link_size, link_offset, 1, file_size)?;
    validate_section("string_ids", string_ids_size, string_ids_offset, 4, file_size)?;
    validate_section("type_ids", type_ids_size, type_ids_offset, 4, file_size)?;
    validate_section("proto_ids", proto_ids_size, proto_ids_offset, 12, file_size)?;
    validate_section("field_ids", field_ids_size, field_ids_offset, 8, file_size)?;
    validate_section("method_ids", method_ids_size, method_ids_offset, 8, file_size)?;
    validate_section("class_defs", class_defs_size, class_defs_offset, 32, file_size)?;

    if data_size == 0 {
        if data_offset != 0 {
            return Err(DexError::InvalidSection {
                name: "data",
                size: data_size,
                offset: data_offset,
            });
        }
    } else {
        let end = data_offset
            .checked_add(data_size)
            .ok_or(DexError::SizeOverflow)?;
        if data_offset < HEADER_SIZE as u32 || end > file_size || data_offset % 4 != 0 {
            return Err(DexError::SectionOutOfBounds("data"));
        }
    }
    if map_offset != 0
        && (map_offset < HEADER_SIZE as u32
            || map_offset.checked_add(4).ok_or(DexError::SizeOverflow)? > file_size)
    {
        return Err(DexError::SectionOutOfBounds("map"));
    }

    Ok(DexHeader {
        version: version.to_owned(),
        checksum,
        file_size,
        header_size,
        endian_tag,
        link_size,
        link_offset,
        map_offset,
        string_ids_size,
        string_ids_offset,
        type_ids_size,
        type_ids_offset,
        proto_ids_size,
        proto_ids_offset,
        field_ids_size,
        field_ids_offset,
        method_ids_size,
        method_ids_offset,
        class_defs_size,
        class_defs_offset,
        data_size,
        data_offset,
    })
}

#[cfg(test)]
mod tests {
    use super::*;

    fn minimal_dex() -> Vec<u8> {
        let mut bytes = vec![0_u8; HEADER_SIZE];
        bytes[0..8].copy_from_slice(b"dex\n035\0");
        bytes[32..36].copy_from_slice(&(HEADER_SIZE as u32).to_le_bytes());
        bytes[36..40].copy_from_slice(&(HEADER_SIZE as u32).to_le_bytes());
        bytes[40..44].copy_from_slice(&ENDIAN_CONSTANT.to_le_bytes());
        bytes
    }

    #[test]
    fn parses_minimal_valid_header() {
        let header = parse_dex_header(&minimal_dex()).unwrap();
        assert_eq!(header.version, "035");
        assert_eq!(header.file_size, HEADER_SIZE as u32);
    }

    #[test]
    fn rejects_bad_magic() {
        let mut bytes = minimal_dex();
        bytes[0] = b'x';
        assert_eq!(parse_dex_header(&bytes), Err(DexError::InvalidMagic));
    }

    #[test]
    fn rejects_file_size_mismatch() {
        let mut bytes = minimal_dex();
        bytes[32..36].copy_from_slice(&100_u32.to_le_bytes());
        assert!(matches!(
            parse_dex_header(&bytes),
            Err(DexError::DeclaredFileSizeMismatch { .. })
        ));
    }

    #[test]
    fn rejects_out_of_bounds_string_table() {
        let mut bytes = minimal_dex();
        bytes[56..60].copy_from_slice(&1_u32.to_le_bytes());
        bytes[60..64].copy_from_slice(&128_u32.to_le_bytes());
        assert_eq!(
            parse_dex_header(&bytes),
            Err(DexError::SectionOutOfBounds("string_ids"))
        );
    }
}
