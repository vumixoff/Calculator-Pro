// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System;

namespace CalculatorApp.ViewModel.Common
{
    public static class ReleaseVersion
    {
        /// <summary>
        /// True when a release tag such as "v1.3" is newer than the installed version.
        /// </summary>
        public static bool IsNewer(string tag, int major, int minor, int build)
        {
            return Version.TryParse((tag ?? string.Empty).TrimStart('v', 'V'), out var release)
                && new Version(release.Major, release.Minor, Math.Max(release.Build, 0)) > new Version(major, minor, build);
        }
    }
}
