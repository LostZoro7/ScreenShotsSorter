using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ScreenShotsSorter;

public sealed record LogItem(DateTime Time, string Text, bool Ok)
{
    public string When => Time.ToString("HH:mm:ss");
}

/// <summary>
/// Event-driven engine: no polling loop. FileSystemWatchers wake it only when a file appears.
/// </summary>
public sealed class Sorter
{
    static readonly EnumerationOptions Deep = new() { RecurseSubdirectories = true, IgnoreInaccessible = true };

    readonly List<FileSystemWatcher> _watchers = new();
    readonly HashSet<string> _pending = new(StringComparer.OrdinalIgnoreCase);
    CancellationTokenSource _cts = new();
    Settings _s = new();
    HashSet<string> _exts = new();
    int _moved;
    int _folders;
    int _scanning;
    Timer? _timer;
    readonly LinkedList<LogItem> _recent = new();   // newest first; tiny, so it stays cheap while the window is closed

    public int Moved => _moved;
    public int WatchCount => _folders;
    public event Action<LogItem>? Logged;

    public void Start(Settings s)
    {
        Stop();
        _s = s;
        _exts = s.Extensions
            .Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(x => "." + x.Trim().TrimStart('.').ToLowerInvariant())
            .ToHashSet();

        if (s.Paused || string.IsNullOrWhiteSpace(s.Destination)) return;

        _cts = new CancellationTokenSource();
        var existing = s.Sources.Where(Directory.Exists).ToList();
        _folders = existing.Count;

        if (s.CheckSeconds > 0)
        {
            // Interval mode: no watchers at all. Sleep, wake every N seconds, scan, sleep again.
            var every = TimeSpan.FromSeconds(s.CheckSeconds);
            _timer = new Timer(_ => ScanNow(), null, every, every);
            ScanNow();
            return;
        }

        foreach (var src in existing)
        {
            try
            {
                var w = new FileSystemWatcher(src)
                {
                    IncludeSubdirectories = true,               // root folder => every game subfolder
                    NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName,
                    InternalBufferSize = 65536
                };
                w.Created += (_, e) => Queue(e.FullPath);
                w.Renamed += (_, e) => Queue(e.FullPath);
                w.Error += (_, _) => ScanNow();                 // buffer overflow => catch up with a scan
                w.EnableRaisingEvents = true;
                _watchers.Add(w);
            }
            catch { }
        }
        ScanNow();
    }

    public void Stop()
    {
        _cts.Cancel();
        _timer?.Dispose();
        _timer = null;
        _folders = 0;
        Volatile.Write(ref _scanning, 0);
        foreach (var w in _watchers) w.Dispose();
        _watchers.Clear();
        lock (_pending) _pending.Clear();
    }

    public void ScanNow()
    {
        var ct = _cts.Token;
        if (ct.IsCancellationRequested) return;
        if (Interlocked.Exchange(ref _scanning, 1) == 1) return;   // a scan is already running
        var srcs = _s.Sources.ToList();
        Task.Run(() =>
        {
            try
            {
                foreach (var src in srcs.Where(Directory.Exists))
                    foreach (var f in Directory.EnumerateFiles(src, "*", Deep))
                    {
                        if (ct.IsCancellationRequested) return;
                        Queue(f);
                    }
            }
            catch { }
            finally { Volatile.Write(ref _scanning, 0); }
        });
    }

    void Queue(string path)
    {
        var ct = _cts.Token;
        if (ct.IsCancellationRequested) return;

        if (Directory.Exists(path))   // a new game folder appeared with files already inside
        {
            Task.Run(() => { foreach (var f in Directory.EnumerateFiles(path, "*", Deep)) Queue(f); }, ct);
            return;
        }
        if (!_exts.Contains(Path.GetExtension(path).ToLowerInvariant())) return;
        if (IsInDestination(path)) return;
        lock (_pending) if (!_pending.Add(path)) return;
        _ = Task.Run(() => MoveWhenReady(path, ct), ct);
    }

    bool IsInDestination(string path)
    {
        try
        {
            var d = Path.GetFullPath(_s.Destination).TrimEnd('\\') + "\\";
            return path.StartsWith(d, StringComparison.OrdinalIgnoreCase);
        }
        catch { return false; }
    }

    async Task MoveWhenReady(string path, CancellationToken ct)
    {
        var name = Path.GetFileName(path);
        try
        {
            await Task.Delay(400, ct);
            for (int i = 0; i < 60; i++)             // ~30 s of patience for the capture tool
            {
                if (!File.Exists(path)) return;
                try
                {
                    using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None)) { } // still being written?
                    var target = Target(path);
                    if (target == null) { Log($"Skipped {name} (already exists)", false); return; }
                    Directory.CreateDirectory(_s.Destination);
                    File.Move(path, target, _s.Duplicates == DupMode.Overwrite);
                    Interlocked.Increment(ref _moved);
                    Log($"Moved {name}", true);
                    return;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    await Task.Delay(500, ct);
                }
            }
            Log($"Couldn't move {name} (still locked)", false);
        }
        catch (OperationCanceledException) { }
        finally { lock (_pending) _pending.Remove(path); }
    }

    string? Target(string path)
    {
        var name = Path.GetFileName(path);
        var t = Path.Combine(_s.Destination, name);
        if (!File.Exists(t) || _s.Duplicates == DupMode.Overwrite) return t;
        if (_s.Duplicates == DupMode.Skip) return null;

        var b = Path.GetFileNameWithoutExtension(name);
        var x = Path.GetExtension(name);
        var stamp = DateTime.Now.ToString("yyyy.MM.dd_HH.mm.ss");
        t = Path.Combine(_s.Destination, $"{b}_{stamp}{x}");
        for (int n = 2; File.Exists(t); n++) t = Path.Combine(_s.Destination, $"{b}_{stamp}_{n}{x}");
        return t;
    }

    public List<LogItem> Recent()
    {
        lock (_recent) return _recent.ToList();
    }

    void Log(string text, bool ok)
    {
        var item = new LogItem(DateTime.Now, text, ok);
        lock (_recent)
        {
            _recent.AddFirst(item);
            while (_recent.Count > 500) _recent.RemoveLast();
        }
        Logged?.Invoke(item);
    }
}