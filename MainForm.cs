using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using IsoMaker.Iso;

namespace IsoMaker;

public sealed partial class MainForm : Form
{
    private readonly Font _headerFont = new("Segoe UI", 9f, FontStyle.Bold);
    private readonly Icon? _appIcon = LoadAppIcon();

    private readonly InputSelection _selection = new();
    private readonly System.Collections.Concurrent.ConcurrentQueue<string> _pending = new();
    private CancellationTokenSource? _cancellation;
    private bool _busy;
    private string? _lastImage;
    private double _lastReported;
    private bool _labelTouched;

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
    private static extern int SetWindowTheme(IntPtr hwnd, string appName, string? idList);

    public MainForm(IEnumerable<string> initial)
    {
        DoubleBuffered = true;
        InitializeComponent();

        if (_appIcon is not null)
        {
            Icon = _appIcon;
            try { iconBox.Image = new Bitmap(_appIcon.ToBitmap(), new Size(46, 46)); } catch { }
        }

        WireEvents();

        var any = false;
        foreach (var path in initial) { _selection.Add(path); any = true; }
        RefreshFromSelection(any);
    }

    private void WireEvents()
    {
        _list.DrawColumnHeader += OnDrawColumnHeader;
        _list.DrawItem += OnDrawItem;
        _list.DrawSubItem += OnDrawSubItem;
        _list.Resize += (_, _) => RelayoutColumns();
        _list.KeyDown += (_, e) => { if (e.KeyCode == Keys.Delete) RemoveSelected(); };
        _list.DragEnter += OnDragEnter;
        _list.DragDrop += OnDragDrop;
        DragEnter += OnDragEnter;
        DragDrop += OnDragDrop;
        AllowDrop = true;
        _list.AllowDrop = true;

        addFiles.Click += (_, _) => PickFiles();
        addFolder.Click += (_, _) => PickFolder();
        remove.Click += (_, _) => RemoveSelected();
        clear.Click += (_, _) => { _selection.Files.Clear(); _selection.Folders.Clear(); RefreshFromSelection(false); };

        _label.TextChanged += (_, _) => _labelTouched = true;
        _udf.CheckedChanged += (_, _) => _joliet.Enabled = _udf.Checked;

        browseBoot.Click += (_, _) => PickBoot();
        clearBoot.Click += (_, _) => _boot.Text = string.Empty;
        browseOut.Click += (_, _) => PickOutput();

        _create.Click += async (_, _) => await CreateAsync();
        _cancel.Click += (_, _) => _cancellation?.Cancel();

        _openImage.LinkClicked += (_, _) =>
        {
            if (_lastImage is null) return;
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", $"/select,\"{_lastImage}\"") { UseShellExecute = true }); }
            catch { }
        };
    }

    private static Icon? LoadAppIcon()
    {
        try
        {
            using var stream = typeof(MainForm).Assembly.GetManifestResourceStream("IsoMaker.ico");
            return stream is null ? null : new Icon(stream);
        }
        catch { return null; }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        try
        {
            var on = 1;
            DwmSetWindowAttribute(Handle, 19, ref on, sizeof(int));
            DwmSetWindowAttribute(Handle, 20, ref on, sizeof(int));
            DwmSetWindowAttribute(Handle, 35, ref on, sizeof(int));
        }
        catch { }
        try { SetWindowTheme(_list.Handle, "DarkMode_Explorer", null); } catch { }
    }

    /// <summary>
    /// Called from the pipe listener when another IsoMaker process (one per extra selected file)
    /// forwards its paths. Safe to call from any thread and before the window is shown.
    /// </summary>
    public void PostPaths(string[] paths)
    {
        foreach (var path in paths) _pending.Enqueue(path);
        if (!IsHandleCreated || IsDisposed) return;
        try { BeginInvoke(DrainPending); } catch { }
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        RelayoutColumns();
        DrainPending();
    }

    private void DrainPending()
    {
        if (IsDisposed) return;
        var added = false;
        while (_pending.TryDequeue(out var path))
        {
            _selection.Add(path);
            added = true;
        }
        if (!added) return;
        _labelTouched = false;
        RefreshFromSelection(false);
        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
        Activate();
    }

    // ------------------------------------------------------------------ list drawing

    private void RelayoutColumns()
    {
        if (_list.Columns.Count < 4) return;
        var fixedWidth = _list.Columns[0].Width + _list.Columns[2].Width + _list.Columns[3].Width;
        var nameWidth = Math.Max(140, _list.ClientSize.Width - fixedWidth - 2);
        if (_list.Columns[1].Width != nameWidth) _list.Columns[1].Width = nameWidth;
    }

    private void OnDrawColumnHeader(object? sender, DrawListViewColumnHeaderEventArgs e)
    {
        var g = e.Graphics;
        using (var b = new SolidBrush(Theme.Surface)) g.FillRectangle(b, e.Bounds);
        using (var pen = new Pen(Theme.Border))
            g.DrawLine(pen, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
        if (e.ColumnIndex == 0) return;

        var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding |
                    TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine;
        var rect = e.Bounds;
        if (e.ColumnIndex == 2)
        {
            flags |= TextFormatFlags.Right;
            rect = new Rectangle(rect.X, rect.Y, rect.Width - 8, rect.Height);
        }
        else
        {
            rect = new Rectangle(rect.X + 4, rect.Y, rect.Width - 8, rect.Height);
        }
        TextRenderer.DrawText(g, e.Header?.Text ?? string.Empty, _headerFont, rect, Theme.Muted, flags);
    }

    private void OnDrawItem(object? sender, DrawListViewItemEventArgs e)
    {
        var g = e.Graphics;
        var bg = e.Item.Selected ? Theme.AccentSoft : Theme.SurfaceAlt;
        using (var b = new SolidBrush(bg)) g.FillRectangle(b, e.Bounds);
        using (var pen = new Pen(Theme.Separator))
            g.DrawLine(pen, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
    }

    private void OnDrawSubItem(object? sender, DrawListViewSubItemEventArgs e)
    {
        var g = e.Graphics;
        if (e.ColumnIndex == 0)
        {
            var subItems = e.Item?.SubItems;
            var isFolder = subItems is not null && subItems.Count > 3 &&
                           string.Equals(subItems[3].Text, "Folder", StringComparison.Ordinal);
            const int size = 7;
            var x = e.Bounds.X + (e.Bounds.Width - size) / 2;
            var y = e.Bounds.Y + (e.Bounds.Height - size) / 2;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var brush = new SolidBrush(isFolder ? Theme.Folder : Theme.Muted);
            g.FillEllipse(brush, x, y, size, size);
            g.SmoothingMode = SmoothingMode.Default;
            return;
        }

        var text = e.SubItem?.Text ?? string.Empty;
        var selected = e.Item?.Selected == true;
        var color = e.ColumnIndex == 1
            ? Theme.Text
            : selected ? Color.FromArgb(198, 205, 219) : Theme.Muted;
        var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding |
                    TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine;
        var rect = e.Bounds;
        if (e.ColumnIndex == 2)
        {
            flags |= TextFormatFlags.Right;
            rect = new Rectangle(rect.X, rect.Y, rect.Width - 8, rect.Height);
        }
        else
        {
            rect = new Rectangle(rect.X + 4, rect.Y, rect.Width - 8, rect.Height);
        }
        TextRenderer.DrawText(g, text, _list.Font, rect, color, flags);
    }

    // ------------------------------------------------------------------ input

    private void OnDragEnter(object? sender, DragEventArgs e)
    {
        if (!_busy && e.Data?.GetDataPresent(DataFormats.FileDrop) == true) e.Effect = DragDropEffects.Copy;
    }

    private void OnDragDrop(object? sender, DragEventArgs e)
    {
        if (_busy) return;
        if (e.Data?.GetData(DataFormats.FileDrop) is string[] paths)
        {
            foreach (var p in paths) _selection.Add(p);
            _labelTouched = false;
            RefreshFromSelection(false);
        }
    }

    private void PickFiles()
    {
        using var dialog = new OpenFileDialog { Multiselect = true, Title = "Files to put in the image" };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        foreach (var f in dialog.FileNames) _selection.Add(f);
        _labelTouched = false;
        RefreshFromSelection(false);
    }

    private void PickFolder()
    {
        using var dialog = new FolderBrowserDialog { Description = "Folder to put in the image" };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        _selection.Add(dialog.SelectedPath);
        _labelTouched = false;
        RefreshFromSelection(false);
    }

    private void PickBoot()
    {
        using var dialog = new OpenFileDialog
        {
            Title = "El Torito boot image",
            Filter = "Boot images (*.bin;*.com;*.img;*.iso)|*.bin;*.com;*.img;*.iso|All files (*.*)|*.*",
        };
        if (dialog.ShowDialog(this) == DialogResult.OK) _boot.Text = dialog.FileName;
    }

    private void PickOutput()
    {
        using var dialog = new SaveFileDialog
        {
            Title = "Save the ISO image",
            Filter = "ISO image (*.iso)|*.iso",
            FileName = SafeFileName(_output.Text),
            InitialDirectory = SafeDirectory(_output.Text),
            OverwritePrompt = true,
        };
        if (dialog.ShowDialog(this) == DialogResult.OK) _output.Text = dialog.FileName;
    }

    private static string SafeFileName(string path)
    {
        var name = string.IsNullOrWhiteSpace(path) ? "image.iso" : Path.GetFileName(path);
        return name.EndsWith(".iso", StringComparison.OrdinalIgnoreCase) ? name : name + ".iso";
    }

    private static string SafeDirectory(string path)
    {
        try
        {
            var dir = string.IsNullOrWhiteSpace(path) ? null : Path.GetDirectoryName(path);
            if (dir is not null && Directory.Exists(dir)) return dir;
        }
        catch { }
        return Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
    }

    private void RemoveSelected()
    {
        foreach (ListViewItem item in _list.SelectedItems)
        {
            if (item.Tag is not string path) continue;
            _selection.Files.RemoveAll(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase));
            _selection.Folders.RemoveAll(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase));
        }
        RefreshFromSelection(false);
    }

    private void RefreshFromSelection(bool forceLabel)
    {
        _list.BeginUpdate();
        _list.Items.Clear();
        foreach (var folder in _selection.Folders)
        {
            var info = new DirectoryInfo(folder);
            _list.Items.Add(new ListViewItem(new[] { "", info.Name, "", "Folder" }) { Tag = folder });
        }
        foreach (var file in _selection.Files)
        {
            var info = new FileInfo(file);
            _list.Items.Add(new ListViewItem(new[]
            {
                "",
                info.Name,
                info.Exists ? FormatSize(info.Length) : "missing",
                info.Exists ? info.Extension.Trim('.').ToUpperInvariant() : "—",
            }) { Tag = file });
        }
        _list.EndUpdate();
        RelayoutColumns();

        if (forceLabel || !_labelTouched) _label.Text = _selection.SuggestLabel();
        UpdateDefaults();

        _create.Enabled = !_busy && !_selection.IsEmpty;
        _status.Text = _selection.IsEmpty ? "Drop something here, or use Add files / Add folder." : Describe();
        _openImage.Visible = false;
    }

    private void UpdateDefaults()
    {
        if (_selection.IsEmpty) return;

        if (string.IsNullOrWhiteSpace(_output.Text))
        {
            var first = _selection.Folders.FirstOrDefault() ?? _selection.Files.FirstOrDefault();
            if (first is not null)
            {
                _output.Text = Path.ChangeExtension(Path.TrimEndingDirectorySeparator(first), ".iso");
            }
        }

        if (string.IsNullOrWhiteSpace(_boot.Text) && _selection.Folders.Count == 1)
        {
            var guess = BootFinder.GuessIn(_selection.Folders[0]);
            if (guess is not null) _boot.Text = guess;
        }
    }

    private string Describe()
    {
        var files = 0;
        long bytes = 0;
        foreach (var folder in _selection.Folders)
        {
            try
            {
                foreach (var f in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
                {
                    files++;
                    bytes += new FileInfo(f).Length;
                }
            }
            catch { }
        }
        foreach (var file in _selection.Files)
        {
            files++;
            try { var info = new FileInfo(file); if (info.Exists) bytes += info.Length; } catch { }
        }
        return $"{_selection.Folders.Count + _selection.Files.Count} item(s) — {files} file(s), {FormatSize(bytes)}";
    }

    private static string FormatSize(long bytes)
    {
        string[] units = { "B", "KB", "MB", "GB", "TB" };
        double value = bytes;
        var unit = 0;
        while (value >= 1024 && unit < units.Length - 1) { value /= 1024; unit++; }
        return $"{value:0.##} {units[unit]}";
    }

    // ------------------------------------------------------------------ build

    private async Task CreateAsync()
    {
        if (_busy || _selection.IsEmpty) return;

        var target = _output.Text.Trim();
        if (string.IsNullOrWhiteSpace(target))
        {
            PickOutput();
            target = _output.Text.Trim();
            if (string.IsNullOrWhiteSpace(target)) return;
        }
        if (!target.EndsWith(".iso", StringComparison.OrdinalIgnoreCase)) target += ".iso";

        var full = Path.GetFullPath(target);
        var directory = Path.GetDirectoryName(full);
        if (directory is null || !Directory.Exists(directory))
        {
            MessageBox.Show(this, $"The folder '{directory}' does not exist.", "IsoMaker",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (File.Exists(full))
        {
            var answer = MessageBox.Show(this, $"'{Path.GetFileName(full)}' already exists. Replace it?",
                "IsoMaker", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (answer != DialogResult.Yes) return;
        }

        var label = string.IsNullOrWhiteSpace(_label.Text) ? _selection.SuggestLabel() : _label.Text.Trim();
        var options = new IsoOptions
        {
            VolumeLabel = label,
            Udf = _udf.Checked,
            Joliet = _joliet.Checked,
        };
        if (!string.IsNullOrWhiteSpace(_boot.Text))
        {
            if (!File.Exists(_boot.Text))
            {
                MessageBox.Show(this, "That boot image file cannot be found.", "IsoMaker",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            options.Boot = BootFinder.FromFile(_boot.Text);
        }

        var engine = IsoEngine.Detect();
        SetBusy(true, engine.Available ? "Preparing (using " + engine.Name + ")" : "Preparing (built-in writer)");
        _cancellation = new CancellationTokenSource();
        var token = _cancellation.Token;
        _lastImage = full;
        _lastReported = -1;

        var reporter = new Progress<(double fraction, string stage)>(p =>
        {
            _progress.Value = (int)Math.Round(Math.Clamp(p.fraction, 0, 1) * _progress.Maximum);
            _status.Text = p.stage;
        });

        try
        {
            var skipped = new List<string>();
            await Task.Run(() =>
            {
                if (engine.Available)
                {
                    // The external engine works from one staged root, so the disc keeps its
                    // folders; the built-in writer reads the same staged files as a tree.
                    string? staging = null;
                    try
                    {
                        _selection.Stage(out staging, out var stageSkipped);
                        skipped.AddRange(stageSkipped);
                        token.ThrowIfCancellationRequested();

                        if (Directory.EnumerateFileSystemEntries(staging).Any())
                        {
                            IsoEngine.Build(options, new List<string> { staging }, full, _ => { }, token);
                            return;
                        }
                    }
                    catch (OperationCanceledException) { throw; }
                    catch (Exception ex)
                    {
                        skipped.Add("engine: " + ex.Message);
                    }
                    finally
                    {
                        TryRemoveStaging(staging);
                    }
                }

                token.ThrowIfCancellationRequested();
                var tree = _selection.BuildTree(out var skippedPaths);
                skipped.AddRange(skippedPaths);

                using var stream = new FileStream(full, FileMode.Create, FileAccess.ReadWrite, FileShare.None, 1 << 20);
                var writer = new IsoWriter(tree, options, stream);
                writer.Write(token, (fraction, stage) =>
                {
                    if (fraction - _lastReported < 0.01 && fraction < 1) return;
                    _lastReported = fraction;
                    ((IProgress<(double, string)>)reporter).Report((fraction, stage));
                });
            }, token);

            _progress.Value = _progress.Maximum;
            var size = new FileInfo(full).Length;
            _status.Text = $"Done — {Path.GetFileName(full)}, {FormatSize(size)}, label {label}" +
                           (skipped.Count > 0 ? $" ({skipped.Count} unreadable item(s) skipped)" : string.Empty);
            _openImage.Visible = true;
        }
        catch (OperationCanceledException)
        {
            TryDelete(full);
            _status.Text = "Cancelled — nothing was kept.";
        }
        catch (Exception ex)
        {
            TryDelete(full);
            _status.Text = "Failed.";
            MessageBox.Show(this, ex.Message, "IsoMaker could not build the image", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            _cancellation?.Dispose();
            _cancellation = null;
            SetBusy(false, null);
            if (_progress.Value == _progress.Maximum) _progress.Value = 0;
        }
    }

    private static void TryRemoveStaging(string? path)
    {
        if (string.IsNullOrEmpty(path)) return;
        for (var attempt = 0; attempt < 3; attempt++)
        {
            try { if (Directory.Exists(path)) Directory.Delete(path, recursive: true); return; }
            catch { Thread.Sleep(150); }
        }
    }

    private static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch { }
    }

    private void SetBusy(bool busy, string? status)
    {
        _busy = busy;
        _create.Enabled = !busy && !_selection.IsEmpty;
        _cancel.Enabled = busy;
        _list.Enabled = !busy;
        _label.Enabled = !busy;
        _udf.Enabled = !busy;
        _joliet.Enabled = !busy && _udf.Checked;
        _boot.Enabled = !busy;
        _output.Enabled = !busy;
        UseWaitCursor = busy;
        if (!string.IsNullOrEmpty(status)) _status.Text = status;
    }
}
