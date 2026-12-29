// SPDX-License-Identifier: GPL-3.0-only
using System;
public static class TideEntry
{
    public static string Start() => "Test only";
    public static string Scene(int n, string s) => throw new InvalidOperationException("fixture failure");
}
