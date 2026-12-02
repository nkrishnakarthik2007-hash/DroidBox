//! NKK Runtime: original Android compatibility components.
//!
//! This crate intentionally has no Lunaria dependency. It starts with safe,
//! metadata-only APK/DEX inspection. It does not execute APK code.

pub mod dex;

pub use dex::{DexHeader, DexParseError};

/// Runtime identity. Kept separate from any compatibility backend.
pub const RUNTIME_NAME: &str = "NKK Runtime";
pub const RUNTIME_VERSION: &str = env!("CARGO_PKG_VERSION");
