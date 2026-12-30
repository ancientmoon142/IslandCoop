// SPDX-License-Identifier: GPL-3.0-only OR Apache-2.0
// Keep the previous framework file intact until a full asset has been read.
use std::{
    fs::{self, File, OpenOptions},
    io::{self, Read, Write},
    path::Path,
    sync::atomic::{AtomicUsize, Ordering},
};

static ID: AtomicUsize = AtomicUsize::new(0);

struct Partial<'a>(&'a Path);
impl Drop for Partial<'_> {
    fn drop(&mut self) { let _ = fs::remove_file(self.0); }
}

fn unchanged(file: &Path, expected: &[u8]) -> io::Result<bool> {
    if !file.is_file() || fs::metadata(file)?.len() != expected.len() as u64 { return Ok(false); }
    let mut input = File::open(file)?;
    let mut block = [0; 8192];
    for part in expected.chunks(block.len()) {
        input.read_exact(&mut block[..part.len()])?;
        if part != &block[..part.len()] { return Ok(false); }
    }
    Ok(true)
}

pub fn ensure(input: &mut impl Read, path: &Path, size: u64, patch_date: i64) -> io::Result<()> {
    let important = matches!(path.file_name().and_then(|s| s.to_str()),
        Some("Il2CppAssemblyGenerator.dll" | "UnityDependencies_2019.4.38.zip"));
    if let Ok(meta) = fs::symlink_metadata(path) {
        if !meta.is_file() { return Err(io::Error::other("Invalid framework file")); }
        let newer = meta.modified()?.duration_since(std::time::UNIX_EPOCH)
            .map(|d| d.as_secs() as i64 >= patch_date).unwrap_or(false);
        if !important && newer && meta.len() == size { return Ok(()); }
    }

    if important {
        if size > 4 * 1024 * 1024 { return Err(io::Error::other("Unexpected package size")); }
        let mut bytes = Vec::with_capacity(size as usize);
        input.take(size + 1).read_to_end(&mut bytes)?;
        if bytes.len() as u64 != size { return Err(io::Error::other("Incomplete startup file")); }
        if unchanged(path, &bytes)? { return Ok(()); }
        return write(&mut &bytes[..], path, size);
    }
    write(input, path, size)
}

fn write(input: &mut impl Read, path: &Path, size: u64) -> io::Result<()> {
    let stamp = std::time::SystemTime::now().duration_since(std::time::UNIX_EPOCH).unwrap_or_default().as_nanos();
    let temp = path.with_file_name(format!(".island-{}-{}-{}.tmp", std::process::id(), stamp, ID.fetch_add(1, Ordering::Relaxed)));
    let mut file = OpenOptions::new().write(true).create_new(true).open(&temp)?;
    let _cleanup = Partial(&temp);
    let mut block = vec![0; 32768];
    let mut written = 0u64;
    loop {
        let n = input.read(&mut block)?;
        if n == 0 { break; }
        written += n as u64;
        if written > size { return Err(io::Error::other("Oversize asset")); }
        file.write_all(&block[..n])?;
    }
    file.flush()?;
    if written != size || file.metadata()?.len() != size { return Err(io::Error::other("Incomplete asset")); }
    drop(file);
    fs::rename(&temp, path)
}

#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn retry_after_short_input() {
        let folder = std::env::temp_dir().join(format!("island-test-{}", std::process::id()));
        fs::create_dir(&folder).unwrap();
        for name in ["ordinary", "Il2CppAssemblyGenerator.dll", "UnityDependencies_2019.4.38.zip"] {
            let p = folder.join(name);
            fs::write(&p, b"old").unwrap();
            assert!(ensure(&mut &b"x"[..], &p, 5, 0).is_err());
            assert!(ensure(&mut &b"extra!"[..], &p, 5, 0).is_err());
            assert_eq!(fs::read(&p).unwrap(), b"old");
            assert_eq!(fs::read_dir(&folder).unwrap().count(), 1);
            ensure(&mut &b"hello"[..], &p, 5, 0).unwrap();
            assert_eq!(fs::read(&p).unwrap(), b"hello");
            ensure(&mut &b"HELLO"[..], &p, 5, 0).unwrap();
            assert_eq!(fs::read(&p).unwrap(), if name == "ordinary" { b"hello" } else { b"HELLO" });
            fs::remove_file(&p).unwrap();
        }
        fs::remove_dir(folder).unwrap();
    }
}
