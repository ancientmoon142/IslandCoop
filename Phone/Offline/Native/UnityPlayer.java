// SPDX-License-Identifier: GPL-3.0-only OR Apache-2.0
// ART test double only. No Activity, game code or installed package.
package com.unity3d.player;
public final class UnityPlayer {
    public static android.app.Activity currentActivity;
    public static void main(String[] args) {
        if (currentActivity != null || args.length != 1) throw new AssertionError();
        System.load(args[0]);
        if (currentActivity != null) throw new AssertionError();
        System.out.println("BOOTSTRAP_ART_NULL_ACTIVITY_PASS");
    }
}
