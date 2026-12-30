// SPDX-License-Identifier: GPL-3.0-only OR Apache-2.0
// Android bootstrap asset reader for IslandCoop. Bounded local JNI frames,
// checked reads, per file staging and no changes to saves or user mods.
use crate::{errors::DynErr, melonenv::paths};
use jni::{objects::{JObject, JObjectArray, JString, JValue}, JNIEnv};
use ndk_sys::{AAsset, AAssetManager};
use std::{ffi::CString, fs, io::{self, Read}, path::Path};
#[path = "copy.rs"]
mod copy;

struct Asset(*mut AAsset);

impl Asset {
    fn open(manager: *mut AAssetManager, path: &str) -> Result<Self, DynErr> {
        let name = CString::new(path)?;
        let handle = unsafe { ndk_sys::AAssetManager_open(manager, name.as_ptr(), ndk_sys::AASSET_MODE_STREAMING as i32) };
        if handle.is_null() { return Err(format!("Missing framework file {path}").into()); }
        Ok(Self(handle))
    }
    fn length(&self) -> Result<u64, DynErr> {
        Ok(unsafe { ndk_sys::AAsset_getLength64(self.0) }.try_into()?)
    }
}
impl Drop for Asset {
    fn drop(&mut self) { unsafe { ndk_sys::AAsset_close(self.0); } }
}
impl Read for Asset {
    fn read(&mut self, out: &mut [u8]) -> io::Result<usize> {
        let n = unsafe { ndk_sys::AAsset_read(self.0, out.as_mut_ptr().cast(), out.len()) };
        if n < 0 { return Err(io::Error::other("Android asset read failed")); }
        Ok(n as usize)
    }
}

fn copy_path(env: &mut JNIEnv, obj: &JObject, manager: *mut AAssetManager, name: &str,
             root: &Path, date: i64) -> Result<(), DynErr> {
    let full = root.join(name);
    let text = env.new_string(name)?;
    let entries: JObjectArray = env.call_method(obj, "list", "(Ljava/lang/String;)[Ljava/lang/String;",
        &[JValue::Object(text.as_ref())])?.l()?.into();
    let n = env.get_array_length(&entries)?;
    if n == 0 {
        let mut asset = Asset::open(manager, name)?;
        let size = asset.length()?;
        copy::ensure(&mut asset, &full, size, date)?;
    } else {
        fs::create_dir_all(&full)?;
        if !fs::symlink_metadata(&full)?.is_dir() { return Err("Invalid framework directory".into()); }
        for index in 0..n {
            env.with_local_frame(24, |local| -> Result<(), DynErr> {
                let item = JString::from(local.get_object_array_element(&entries, index)?);
                let child: String = local.get_string(&item)?.into();
                if matches!(child.as_str(), "" | "." | "..") || child.contains(['/', '\\']) {
                    return Err("Invalid Android asset name".into());
                }
                copy_path(local, obj, manager, &format!("{name}/{child}"), root, date)
            })?;
        }
    }
    Ok(())
}

pub fn copy_melonloader_data(env: &mut JNIEnv) -> Result<(), DynErr> {
    let current = env.get_static_field("com/unity3d/player/UnityPlayer",
        "currentActivity", "Landroid/app/Activity;")?.l()?;
    let obj = env.call_method(current, "getAssets", "()Landroid/content/res/AssetManager;", &[])?.l()?;
    if obj.is_null() { return Err("No AssetManager".into()); }
    let manager = unsafe { ndk_sys::AAssetManager_fromJava(env.get_native_interface(), obj.as_raw()) };
    if manager.is_null() { return Err("No native AssetManager".into()); }
    let mut date = String::new();
    Asset::open(manager, "lemon_patch_date.txt")?.take(128).read_to_string(&mut date)?;
    let modified = chrono::DateTime::parse_from_rfc3339(&date)?.timestamp();
    copy_path(env, &obj, manager, "MelonLoader", &paths::BASE_DIR.0, modified)?;
    copy_path(env, &obj, manager, "dotnet", &paths::get_internal_data_path()?, modified)
}
