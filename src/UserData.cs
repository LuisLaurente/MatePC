using System;
using System.IO;

static class UserData {
    public static readonly string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"MatePC");
    public static readonly string Resume=Path.Combine(Root,"resume.bin");
    public static void ClearResume() {
        if (File.Exists(Resume)) File.Delete(Resume);
    }
}
