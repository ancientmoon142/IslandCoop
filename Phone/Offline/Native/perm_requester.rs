// SPDX-License-Identifier: GPL-3.0-only OR Apache-2.0
// IslandCoop contributors 2026-12-30
// Replaces the synchronous permission retry loop with standard Android APIs.
use jni::{objects::{JObject, JValue}, JNIEnv};
#[path = "policy.rs"]
mod policy;

struct Android<'a, 'j> {
    env: &'a mut JNIEnv<'j>,
    activity: JObject<'j>,
}

const READ: &str = "android.permission.READ_EXTERNAL_STORAGE";
const WRITE: &str = "android.permission.WRITE_EXTERNAL_STORAGE";
const TARGET: &str = "com.winterspringgames.survivaljourney";

impl Android<'_, '_> {
    fn granted(&mut self, name: &str) -> jni::errors::Result<bool> {
        let value = self.env.new_string(name)?;
        Ok(self.env.call_method(&self.activity, "checkSelfPermission", "(Ljava/lang/String;)I",
            &[JValue::Object(value.as_ref())])?.i()? == 0)
    }

    fn legacy(&mut self) -> jni::errors::Result<()> {
        let list = self.env.new_object_array(2, "java/lang/String", JObject::null())?;
        for (index, name) in [READ, WRITE].iter().enumerate() {
            let permission = self.env.new_string(*name)?;
            self.env.set_object_array_element(&list, index as i32, permission)?;
        }
        self.env.call_method(&self.activity, "requestPermissions", "([Ljava/lang/String;I)V",
            &[JValue::Object(list.as_ref()), JValue::Int(6180)])?;
        Ok(())
    }

    fn all_apps(&mut self) -> jni::errors::Result<()> {
        let action = self.env.new_string("android.settings.MANAGE_ALL_FILES_ACCESS_PERMISSION")?;
        let intent = self.env.new_object("android/content/Intent", "(Ljava/lang/String;)V",
            &[JValue::Object(action.as_ref())])?;
        self.env.call_method(&self.activity, "startActivity", "(Landroid/content/Intent;)V",
            &[JValue::Object(&intent)])?;
        Ok(())
    }

    fn settings(&mut self) -> jni::errors::Result<()> {
        let url = self.env.new_string(format!("package:{}", TARGET))?;
        let package_uri = self.env.call_static_method("android/net/Uri", "parse",
            "(Ljava/lang/String;)Landroid/net/Uri;", &[JValue::Object(url.as_ref())])?.l()?;
        let action = self.env.new_string("android.settings.MANAGE_APP_ALL_FILES_ACCESS_PERMISSION")?;
        let intent = self.env.new_object("android/content/Intent",
            "(Ljava/lang/String;Landroid/net/Uri;)V",
            &[JValue::Object(action.as_ref()), JValue::Object(&package_uri)])?;
        self.env.call_method(&self.activity, "startActivity", "(Landroid/content/Intent;)V",
            &[JValue::Object(&intent)])?;
        Ok(())
    }
}

impl policy::Storage for Android<'_, '_> {
    fn sdk(&mut self) -> Result<i32, ()> {
        self.env.get_static_field("android/os/Build$VERSION", "SDK_INT", "I")
            .and_then(|v| v.i()).map_err(|_| ())
    }
    fn legacy_granted(&mut self) -> Result<bool, ()> {
        Ok(self.granted(READ).map_err(|_| ())? && self.granted(WRITE).map_err(|_| ())?)
    }
    fn manager_granted(&mut self) -> Result<bool, ()> {
        self.env.call_static_method("android/os/Environment", "isExternalStorageManager", "()Z", &[])
            .and_then(|v| v.z()).map_err(|_| ())
    }
    fn request_legacy(&mut self) { let _ = self.legacy(); }
    fn request_manager(&mut self) {
        if self.settings().is_err() && self.env.exception_check().unwrap_or(false) {
            // A vendor ROM can omit the per-package screen. Try the system
            // list once and always recheck the actual grant on the next start.
            if self.env.exception_clear().is_ok() { let _ = self.all_apps(); }
        }
    }
}

fn check(env: &mut JNIEnv) -> jni::errors::Result<bool> {
    let activity = env.get_static_field("com/unity3d/player/UnityPlayer",
        "currentActivity", "Landroid/app/Activity;")?.l()?;
    if activity.is_null() { return Ok(false); }
    let package = env.call_method(&activity, "getPackageName", "()Ljava/lang/String;", &[])?.l()?;
    let name: String = env.get_string(&package.into())?.into();
    if name != TARGET { return Ok(false); }
    Ok(policy::ready(&mut Android { env, activity }))
}

pub fn ensure_perms(env: &mut JNIEnv) -> bool {
    if env.exception_check().unwrap_or(true) { return false; }
    let ready = check(env).unwrap_or(false);
    if env.exception_check().unwrap_or(true) {
        // Do not let a missing vendor settings activity stop the game.
        let _ = env.exception_clear();
        return false;
    }
    ready
}
