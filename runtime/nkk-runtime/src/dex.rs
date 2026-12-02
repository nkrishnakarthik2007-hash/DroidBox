//! Minimal, bounds-checked DEX header reader.
//!
//! This is a file-format parser only; it is not a Dalvik/ART interpreter.

use std::convert::TryInto;

const HEADER_SIZE: usize = 0x70;
const ENDIAN_CONSTANT: u32 = 0x1234_5678;
const REVERSE_ENDIAN_CONSTANT: u32 = 0x78_56_34_12;

#[derive(Debug, Clone, PartialEq, Eq)]
pub enum DexParseError {
    TooSmall,
    BadMagic,
    UnsupportedVersion,
    BadHeaderSize(u32),
    BadEndianTag(u32),
    FileSizeMismatch {
        declared: u32,
        actual: usize,
    },
    SectionOutOfBounds {
        name: &'static str,
        count: u32,
        offset: u32,
    },
    MisalignedOffset {
        name: &'static str,
        offset: u32,
    },
}

#[derive(Debug, Clone, PartialEq, Eq)]
pub struct DexHeader {
    pub version: String,
    pub checksum: u32,
    pub file_size: u32,
    pub header_size: u32,
    pub endian_tag: u32,
    pub string_ids_size: u32,
    pub string_ids_off: u32,
    pub type_ids_size: u32,
    pub type_ids_off: u32,
    pub proto_ids_size: u32,
    pub proto_ids_off: u32,
    pub field_ids_size: u32,
    pub field_ids_off: u32,
    pub method_ids_size: u32,
    pub method_ids_off: u32,
    pub class_defs_size: u32,
    pub class_defs_off: u32,
    pub data_size: u32,
    pub data_off: u32,
}

fn u32_at(bytes: &[u8], offset: usize) -> u32 {
    u32::from_le_bytes(
        bytes[offset..offset + 4]
            .try_into()
            .expect("fixed DEX header slice"),
    )
}

fn validate_section(
    name: &'static str,
    count: u32,
    offset: u32,
    item_size: u32,
    file_size: u32,
) -> Result<(), DexParseError> {
    if count == 0 {
        return if offset == 0 {
            Ok(())
        } else if offset as u64 <= file_size as u64 {
            Ok(())
        } else {
            Err(DexParseError::SectionOutOfBounds {
                name,
                count,
                offset,
            })
        };
    }

    if offset == 0 || offset % 4 != 0 {
        return Err(DexParseError::MisalignedOffset { name, offset });
    }

    let end = (offset as u64) + (count as u64) * (item_size as u64);
    if end > file_size as u64 {
        return Err(DexParseError::SectionOutOfBounds {
            name,
            count,
            offset,
        });
    }

    Ok(())
}

impl DexHeader {
    pub fn parse(bytes: &[u8]) -> Result<Self, DexParseError> {
        if bytes.len() < HEADER_SIZE {
            return Err(DexParseError::TooSmall);
        }

        if &bytes[0..4] != b"dex\n" || bytes[7] != 0 {
            return Err(DexParseError::BadMagic);
        }

        let version_bytes = &bytes[4..7];
        if !version_bytes.iter().all(u8::is_ascii_digit) {
            return Err(DexParseError::UnsupportedVersion);
        }

        let version = std::str::from_utf8(version_bytes)
            .map_err(|_| DexParseError::UnsupportedVersion)?
            .to_owned();
        let checksum = u32_at(bytes, 8);
        let file_size = u32_at(bytes, 32);
        let header_size = u32_at(bytes, 36);
        let endian_tag = u32_at(bytes, 40);

        if header_size != HEADER_SIZE as u32 {
            return Err(DexParseError::BadHeaderSize(header_size));
        }

        if endian_tag != ENDIAN_CONSTANT && endian_tag != REVERSE_ENDIAN_CONSTANT {
            return Err(DexParseError::BadEndianTag(endian_tag));
        }

        if file_size as usize != bytes.len() || file_size < HEADER_SIZE as u32 {
            return Err(DexParseError::FileSizeMismatch {
                declared: file_size,
                actual: bytes.len(),
            });
        }

        let header = Self {
            version,
            checksum,
            file_size,
            header_size,
            endian_tag,
            string_ids_size: u32_at(bytes, 56),
            string_ids_off: u32_at(bytes, 60),
            type_ids_size: u32_at(bytes, 64),
            type_ids_off: u32_at(bytes, 68),
            proto_ids_size: u32_at(bytes, 72),
            proto_ids_off: u32_at(bytes, 76),
            field_ids_size: u32_at(bytes, 80),
            field_ids_off: u32_at(bytes, 84),
            method_ids_size: u32_at(bytes, 88),
            method_ids_off: u32_at(bytes, 92),
            class_defs_size: u32_at(bytes, 96),
            class_defs_off: u32_at(bytes, 100),
            data_size: u32_at(bytes, 104),
            data_off: u32_at(bytes, 108),
        };

        for (name, count, offset, size) in [
            (
                "string_ids",
                header.string_ids_size,
                header.string_ids_off,
                4,
            ),
            ("type_ids", header.type_ids_size, header.type_ids_off, 4),
            ("proto_ids", header.proto_ids_size, header.proto_ids_off, 12),
            ("field_ids", header.field_ids_size, header.field_ids_off, 8),
            (
                "method_ids",
                header.method_ids_size,
                header.method_ids_off,
                8,
            ),
            (
                "class_defs",
                header.class_defs_size,
                header.class_defs_off,
                32,
            ),
        ] {
            validate_section(name, count, offset, size, file_size)?;
        }

        let data_end = (header.data_off as u64) + (header.data_size as u64);
        if header.data_size > 0
            && (header.data_off < HEADER_SIZE as u32 || data_end > file_size as u64)
        {
            return Err(DexParseError::SectionOutOfBounds {
                name: "data",
                count: header.data_size,
                offset: header.data_off,
            });
        }

        Ok(header)
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    fn minimal_dex() -> Vec<u8> {
        let mut bytes = vec![0u8; HEADER_SIZE];
        bytes[0..8].copy_from_slice(b"dex\n035\0");
        bytes[32..36].copy_from_slice(&(HEADER_SIZE as u32).to_le_bytes());
        bytes[36..40].copy_from_slice(&(HEADER_SIZE as u32).to_le_bytes());
        bytes[40..44].copy_from_slice(&ENDIAN_CONSTANT.to_le_bytes());
        bytes
    }

    #[test]
    fn parses_minimal_valid_header() {
        let parsed = DexHeader::parse(&minimal_dex()).unwrap();
        assert_eq!(parsed.version, "035");
        assert_eq!(parsed.file_size, HEADER_SIZE as u32);
    }

    #[test]
    fn rejects_truncated_header() {
        assert_eq!(DexHeader::parse(&[0; 20]), Err(DexParseError::TooSmall));
    }

    #[test]
    fn rejects_bad_magic() {
        let mut bytes = minimal_dex();
        bytes[0] = b'x';
        assert_eq!(DexHeader::parse(&bytes), Err(DexParseError::BadMagic));
    }

    #[test]
    fn rejects_file_size_mismatch() {
        let mut bytes = minimal_dex();
        bytes[32..36].copy_from_slice(&999u32.to_le_bytes());
        assert!(matches!(
            DexHeader::parse(&bytes),
            Err(DexParseError::FileSizeMismatch { .. })
        ));
    }

    #[test]
    fn rejects_out_of_bounds_table() {
        let mut bytes = minimal_dex();
        bytes[56..60].copy_from_slice(&1u32.to_le_bytes());
        bytes[60..64].copy_from_slice(&0x1000u32.to_le_bytes());
        assert!(matches!(
            DexHeader::parse(&bytes),
            Err(DexParseError::SectionOutOfBounds {
                name: "string_ids",
                ..
            })
        ));
    }
}
