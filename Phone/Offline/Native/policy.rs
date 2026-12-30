// SPDX-License-Identifier: GPL-3.0-only OR Apache-2.0
// Storage access for the open source Android bootstrap. Only Android 11+
// can call Environment.isExternalStorageManager. Never wait on the UI thread.

pub trait Storage {
    fn sdk(&mut self) -> Result<i32, ()>;
    fn legacy_granted(&mut self) -> Result<bool, ()>;
    fn manager_granted(&mut self) -> Result<bool, ()>;
    fn request_legacy(&mut self);
    fn request_manager(&mut self);
}

pub fn ready(storage: &mut impl Storage) -> bool {
    let legacy = match storage.sdk() {
        Ok(29) => true,
        Ok(n) if n >= 30 => false,
        _ => return false,
    };
    let grant = if legacy { storage.legacy_granted() } else { storage.manager_granted() };
    match grant {
        Ok(true) => true,
        Ok(false) => {
            if legacy { storage.request_legacy() } else { storage.request_manager() }
            // A request is asynchronous. The next launch rechecks the grant.
            false
        }
        Err(()) => false,
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    struct Device {
        sdk: i32,
        grant: Result<bool, ()>,
        checks: u32,
        prompts: u32,
    }

    impl Storage for Device {
        fn sdk(&mut self) -> Result<i32, ()> { if self.sdk < 0 { Err(()) } else { Ok(self.sdk) } }
        fn legacy_granted(&mut self) -> Result<bool, ()> {
            assert_eq!(self.sdk, 29);
            self.checks += 1;
            self.grant
        }
        fn manager_granted(&mut self) -> Result<bool, ()> {
            assert!(self.sdk >= 30);
            self.checks += 1;
            self.grant
        }
        fn request_legacy(&mut self) { assert_eq!(self.sdk, 29); self.prompts += 1; }
        fn request_manager(&mut self) { assert!(self.sdk >= 30); self.prompts += 1; }
    }

    #[test]
    fn permission_and_restart() {
        for sdk in [-1, 27, 28, 29, 30, 31, 32, 33, 34, 35, 36, 37] {
            for grant in [Ok(false), Ok(true), Err(())] {
                let mut d = Device { sdk, grant, checks: 0, prompts: 0 };
                assert_eq!(ready(&mut d), sdk >= 29 && grant == Ok(true));
                assert_eq!(d.checks, u32::from(sdk >= 29));
                let prompts = u32::from(sdk >= 29 && grant == Ok(false));
                assert_eq!(d.prompts, prompts);
                d.grant = Ok(true);
                assert_eq!(ready(&mut d), sdk >= 29);
                assert_eq!(d.prompts, prompts);
            }
        }
    }
}
