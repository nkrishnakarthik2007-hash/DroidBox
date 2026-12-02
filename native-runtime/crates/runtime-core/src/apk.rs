//! Bounded APK ZIP central-directory inventory.
//!
//! This module inspects archive metadata only. It never extracts files or
//! executes APK code. Actual decompression and manifest/DEX parsing are later
//! milestones and must apply their own size and CPU limits.

use std::collections::HashSet;

const EOCD: &[u8; 4] = b"PK\x05\x06";
const CENTRAL: &[u8; 4] = b"PK\x01\x02";
const MAX_COMMENT: usize = 65_535;
const MAX_ENTRIES: usize = 100_000;
const MAX_ARCHIVE_BYTES: usize = 1_073_741_824;
const MAX_ENTRY_BYTES: u64 = 536_870_912;

#[derive(Debug, Clone, PartialEq, Eq)]
pub struct ApkEntry {
    pub path: String,
    pub compressed_size: u64,
    pub uncompressed_size: u64,
    pub compression_method: u16,
    pub crc32: u32,
    pub is_directory: bool,
}

#[derive(Debug, Clone, PartialEq, Eq)]
pub struct ApkInventory {
    pub entries: Vec<ApkEntry>,
    pub total_uncompressed_bytes: u64,
}

#[derive(Debug, Clone, PartialEq, Eq)]
pub enum ApkError {
    ArchiveTooLarge,
    EndRecordMissing,
    MultiDiskArchive,
    Zip64Unsupported,
    TooManyEntries,
    CentralDirectoryOutOfBounds,
    InvalidCentralDirectory,
    TruncatedEntry,
    EncryptedEntry(String),
    UnsupportedCompression { path: String, method: u16 },
    EntryTooLarge(String),
    UnsafePath(String),
    InvalidUtf8Path,
    DuplicatePath(String),
    SizeOverflow,
}

impl std::fmt::Display for ApkError {
    fn fmt(&self, f: &mut std::fmt::Formatter<'_>) -> std::fmt::Result {
        write!(f, "{self:?}")
    }
}

impl std::error::Error for ApkError {}

fn u16_at(bytes: &[u8], offset: usize) -> Result<u16, ApkError> {
    let value = bytes
        .get(offset..offset + 2)
        .ok_or(ApkError::TruncatedEntry)?;
    Ok(u16::from_le_bytes([value[0], value[1]]))
}

fn u32_at(bytes: &[u8], offset: usize) -> Result<u32, ApkError> {
    let value = bytes
        .get(offset..offset + 4)
        .ok_or(ApkError::TruncatedEntry)?;
    Ok(u32::from_le_bytes([value[0], value[1], value[2], value[3]]))
}

fn safe_archive_path(path: &str) -> bool {
    if path.is_empty() || path.starts_with('/') || path.starts_with('\\') {
        return false;
    }
    if path.contains('\\') || path.contains(':') || path.chars().any(char::is_control) {
        return false;
    }
    path.split('/')
        .all(|part| !part.is_empty() && part != "." && part != "..")
        || (path.ends_with('/')
            && path
                .trim_end_matches('/')
                .split('/')
                .all(|part| !part.is_empty() && part != "." && part != ".."))
}

/// Read a bounded inventory from ZIP bytes. ZIP64 and multi-disk archives are
/// rejected explicitly rather than being partially or ambiguously interpreted.
pub fn inspect_apk(bytes: &[u8]) -> Result<ApkInventory, ApkError> {
    if bytes.len() > MAX_ARCHIVE_BYTES {
        return Err(ApkError::ArchiveTooLarge);
    }
    let search_start = bytes.len().saturating_sub(22 + MAX_COMMENT);
    let eocd_offset = (search_start..=bytes.len().saturating_sub(22))
        .rev()
        .find(|&offset| bytes.get(offset..offset + 4) == Some(EOCD))
        .ok_or(ApkError::EndRecordMissing)?;

    let disk_number = u16_at(bytes, eocd_offset + 4)?;
    let central_disk = u16_at(bytes, eocd_offset + 6)?;
    let disk_entries = u16_at(bytes, eocd_offset + 8)?;
    let total_entries = u16_at(bytes, eocd_offset + 10)?;
    let central_size = u32_at(bytes, eocd_offset + 12)?;
    let central_offset = u32_at(bytes, eocd_offset + 16)?;
    let comment_len = usize::from(u16_at(bytes, eocd_offset + 20)?);

    if disk_number != 0 || central_disk != 0 || disk_entries != total_entries {
        return Err(ApkError::MultiDiskArchive);
    }
    if total_entries == u16::MAX || central_size == u32::MAX || central_offset == u32::MAX {
        return Err(ApkError::Zip64Unsupported);
    }
    if usize::from(total_entries) > MAX_ENTRIES {
        return Err(ApkError::TooManyEntries);
    }
    if eocd_offset + 22 + comment_len != bytes.len() {
        return Err(ApkError::EndRecordMissing);
    }

    let start = usize::try_from(central_offset).map_err(|_| ApkError::SizeOverflow)?;
    let size = usize::try_from(central_size).map_err(|_| ApkError::SizeOverflow)?;
    let end = start.checked_add(size).ok_or(ApkError::SizeOverflow)?;
    if end > eocd_offset || end > bytes.len() {
        return Err(ApkError::CentralDirectoryOutOfBounds);
    }

    let mut cursor = start;
    let mut entries = Vec::with_capacity(usize::from(total_entries));
    let mut paths = HashSet::with_capacity(usize::from(total_entries));
    let mut total_uncompressed_bytes = 0_u64;

    for _ in 0..total_entries {
        if bytes.get(cursor..cursor + 4) != Some(CENTRAL) {
            return Err(ApkError::InvalidCentralDirectory);
        }
        let flags = u16_at(bytes, cursor + 8)?;
        let method = u16_at(bytes, cursor + 10)?;
        let crc32 = u32_at(bytes, cursor + 16)?;
        let compressed_size = u32_at(bytes, cursor + 20)?;
        let uncompressed_size = u32_at(bytes, cursor + 24)?;
        let name_len = usize::from(u16_at(bytes, cursor + 28)?);
        let extra_len = usize::from(u16_at(bytes, cursor + 30)?);
        let entry_comment_len = usize::from(u16_at(bytes, cursor + 32)?);
        let local_header_offset = u32_at(bytes, cursor + 42)?;
        let record_len = 46_usize
            .checked_add(name_len)
            .and_then(|n| n.checked_add(extra_len))
            .and_then(|n| n.checked_add(entry_comment_len))
            .ok_or(ApkError::SizeOverflow)?;
        let record_end = cursor
            .checked_add(record_len)
            .ok_or(ApkError::SizeOverflow)?;
        if record_end > end {
            return Err(ApkError::TruncatedEntry);
        }

        if flags & 0x0001 != 0 {
            let name = String::from_utf8_lossy(&bytes[cursor + 46..cursor + 46 + name_len]);
            return Err(ApkError::EncryptedEntry(name.into_owned()));
        }
        if method != 0 && method != 8 {
            let name = String::from_utf8_lossy(&bytes[cursor + 46..cursor + 46 + name_len]);
            return Err(ApkError::UnsupportedCompression {
                path: name.into_owned(),
                method,
            });
        }
        if compressed_size == u32::MAX
            || uncompressed_size == u32::MAX
            || local_header_offset == u32::MAX
        {
            return Err(ApkError::Zip64Unsupported);
        }
        if u64::from(uncompressed_size) > MAX_ENTRY_BYTES {
            let name = String::from_utf8_lossy(&bytes[cursor + 46..cursor + 46 + name_len]);
            return Err(ApkError::EntryTooLarge(name.into_owned()));
        }

        let raw_name = &bytes[cursor + 46..cursor + 46 + name_len];
        let path = std::str::from_utf8(raw_name)
            .map_err(|_| ApkError::InvalidUtf8Path)?
            .to_owned();
        if !safe_archive_path(&path) {
            return Err(ApkError::UnsafePath(path));
        }
        if !paths.insert(path.clone()) {
            return Err(ApkError::DuplicatePath(path));
        }
        let local_offset =
            usize::try_from(local_header_offset).map_err(|_| ApkError::SizeOverflow)?;
        if bytes.get(local_offset..local_offset + 4) != Some(b"PK\x03\x04") {
            return Err(ApkError::InvalidCentralDirectory);
        }

        total_uncompressed_bytes = total_uncompressed_bytes
            .checked_add(u64::from(uncompressed_size))
            .ok_or(ApkError::SizeOverflow)?;
        entries.push(ApkEntry {
            is_directory: path.ends_with('/'),
            path,
            compressed_size: u64::from(compressed_size),
            uncompressed_size: u64::from(uncompressed_size),
            compression_method: method,
            crc32,
        });
        cursor = record_end;
    }

    if cursor != end {
        return Err(ApkError::InvalidCentralDirectory);
    }

    Ok(ApkInventory {
        entries,
        total_uncompressed_bytes,
    })
}

#[cfg(test)]
mod tests {
    use super::*;

    fn tiny_zip(path: &[u8], flags: u16, method: u16) -> Vec<u8> {
        let mut out = Vec::new();
        let local_offset = 0_u32;
        out.extend_from_slice(b"PK\x03\x04");
        out.extend_from_slice(&20_u16.to_le_bytes());
        out.extend_from_slice(&flags.to_le_bytes());
        out.extend_from_slice(&method.to_le_bytes());
        out.extend_from_slice(&[0; 12]);
        out.extend_from_slice(&(path.len() as u16).to_le_bytes());
        out.extend_from_slice(&0_u16.to_le_bytes());
        out.extend_from_slice(path);

        let central_offset = out.len() as u32;
        out.extend_from_slice(b"PK\x01\x02");
        out.extend_from_slice(&20_u16.to_le_bytes());
        out.extend_from_slice(&20_u16.to_le_bytes());
        out.extend_from_slice(&flags.to_le_bytes());
        out.extend_from_slice(&method.to_le_bytes());
        out.extend_from_slice(&[0; 12]);
        out.extend_from_slice(&(path.len() as u16).to_le_bytes());
        out.extend_from_slice(&0_u16.to_le_bytes());
        out.extend_from_slice(&0_u16.to_le_bytes());
        out.extend_from_slice(&0_u16.to_le_bytes());
        out.extend_from_slice(&0_u16.to_le_bytes());
        out.extend_from_slice(&0_u32.to_le_bytes());
        out.extend_from_slice(&local_offset.to_le_bytes());
        out.extend_from_slice(path);
        let central_size = out.len() as u32 - central_offset;

        out.extend_from_slice(b"PK\x05\x06");
        out.extend_from_slice(&0_u16.to_le_bytes());
        out.extend_from_slice(&0_u16.to_le_bytes());
        out.extend_from_slice(&1_u16.to_le_bytes());
        out.extend_from_slice(&1_u16.to_le_bytes());
        out.extend_from_slice(&central_size.to_le_bytes());
        out.extend_from_slice(&central_offset.to_le_bytes());
        out.extend_from_slice(&0_u16.to_le_bytes());
        out
    }

    #[test]
    fn inventories_a_simple_apk_entry() {
        let inventory = inspect_apk(&tiny_zip(b"classes.dex", 0, 0)).unwrap();
        assert_eq!(inventory.entries.len(), 1);
        assert_eq!(inventory.entries[0].path, "classes.dex");
        assert_eq!(inventory.total_uncompressed_bytes, 0);
    }

    #[test]
    fn rejects_path_traversal() {
        assert!(matches!(
            inspect_apk(&tiny_zip(b"../evil.dex", 0, 0)),
            Err(ApkError::UnsafePath(_))
        ));
    }

    #[test]
    fn rejects_encrypted_entries() {
        assert!(matches!(
            inspect_apk(&tiny_zip(b"classes.dex", 1, 0)),
            Err(ApkError::EncryptedEntry(_))
        ));
    }

    #[test]
    fn rejects_unsupported_compression() {
        assert!(matches!(
            inspect_apk(&tiny_zip(b"classes.dex", 0, 99)),
            Err(ApkError::UnsupportedCompression { .. })
        ));
    }

    #[test]
    fn rejects_non_zip_data() {
        assert_eq!(inspect_apk(b"not a zip"), Err(ApkError::EndRecordMissing));
    }
}
