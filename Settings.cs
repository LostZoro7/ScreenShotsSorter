using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Microsoft.Win32;

namespace ScreenShotsSorter;

public enum DupMode { Rename, Skip, Overwrite }
public enum CloseMode { Ask, Background, Quit }

public sealed class Settings
{
    public List<string> Sources { get; set; } = new();
    public string Destination { get; set; } = "";
    public string Extensions { get; set; } = "png, jpg, jpeg, bmp, webp";
    public DupMode Duplicates { get; set; } = DupMode.Rename;
    /// <summary>0 = react instantly (file watchers). N > 0 = scan the folders every N seconds instead.</summary>
    public int CheckSeconds { get; set; } = 0;
    public bool RunOnStartup { get; set; }
    public bool StartHidden { get; set; }
    public bool ShowTray { get; set; } = true;
    public bool HideFromTaskbar { get; set; }
    public CloseMode OnClose { get; set; } = CloseMode.Ask;
    public bool Paused { get; set; }

    static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ScreenShotsSorter", "settings.json");

    public static Settings Load()
    {
        try { return JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath)) ?? new(); }
        catch { return new(); }
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch { }
    }
}

public static class AutoStart
{
    const string Key = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public static void Set(bool on)
    {
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(Key, true);
            if (k == null) return;
            k.DeleteValue("ShotSorter", false);   // entry from earlier builds of this app
            if (on) k.SetValue("ScreenShotsSorter", $"\"{Environment.ProcessPath}\" --background");
            else k.DeleteValue("ScreenShotsSorter", false);
        }
        catch { }
    }
}
