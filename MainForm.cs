using IsoMaker.Iso;

namespace IsoMaker;

public sealed class MainForm : Form
{
    private readonly ListView _list = new();
    private readonly TextBox _label = new();
    private readonly CheckBox _udf = new();
    private readonly CheckBox _joliet = new();
    private readonly TextBox _boot = new();
    private readonly TextBox _output = new();
    private readonly Button _create = new();
    private readonly Button _cancel = new();
    private readonly ProgressBar _progress = new();
    private readonly Label _status = new();
    private readonly LinkLabel _openImage = new();

    private readonly InputSelection _selection = new();
    private readonly System.Collections.Concurrent.ConcurrentQueue<string> _pending = new();
    private CancellationTokenSource? _cancellation;
    private bool _busy;
    private string? _lastImage;
    private double _lastReported;
    private bool _labelTouched;

    public MainForm(IEnumerable<string> initial)
    {
        Text = "IsoMaker â€” turn files into an ISO";
        MinimumSize = new Size(760, 600);
        Size = new Size(880, 660);
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 9f);

        BuildLayout();

        var any = false;
        foreach (var path in initial) { _selection.Add(path); any = true; }
        _list.DragEnter += OnDragEnter;
        _list.DragDrop += OnDragDrop;
        DragEnter += OnDragEnter;
        DragDrop += OnDragDrop;
        AllowDrop = true;
        _list.AllowDrop = true;

        RefreshFromSelection(any);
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

    // ------------------------------------------------------------------ layout

    private void BuildLayout()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 6,
            Padding = new Padding(14, 12, 14, 10),
        };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var heading = new Label
        {
            AutoSize = true,
            ForeColor = SystemColors.GrayText,
            Margin = new Padding(0, 0, 0, 8),
            Text = "Drop files or folders here â€” together they become the contents of the disc.\n" +
                   "A single folder is used as the disc root; several items keep their own names at the root.",
        };

        _list.View = View.Details;
        _list.FullRowSelect = true;
        _list.HeaderStyle = ColumnHeaderStyle.Nonclickable;
        _list.Dock = DockStyle.Fill;
        _list.Columns.Add("", 24);
        _list.Columns.Add("Name", 380);
        _list.Columns.Add("Size", 110, HorizontalAlignment.Right);
        _list.Columns.Add("Type", 100);
        _list.KeyDown += (_, e) => { if (e.KeyCode == Keys.Delete) RemoveSelected(); };

        var listPanel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = new Padding(0, 0, 0, 10) };
        listPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        listPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        listPanel.Controls.Add(_list, 0, 0);

        var listButtons = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = false, Margin = new Padding(0, 6, 0, 0) };
        var addFiles = new Button { Text = "Add filesâ€¦", AutoSize = true };
        var addFolder = new Button { Text = "Add folderâ€¦", AutoSize = true };
        var remove = new Button { Text = "Remove", AutoSize = true };
        var clear = new Button { Text = "Clear", AutoSize = true };
        addFiles.Click += (_, _) => PickFiles();
        addFolder.Click += (_, _) => PickFolder();
        remove.Click += (_, _) => RemoveSelected();
        clear.Click += (_, _) => { _selection.Files.Clear(); _selection.Folders.Clear(); RefreshFromSelection(false); };
        listButtons.Controls.AddRange(new Control[] { addFiles, addFolder, remove, clear });
        listPanel.Controls.Add(listButtons, 0, 1);

        var options = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 4, RowCount = 3, Margin = new Padding(0, 0, 0, 6) };
        options.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 92));
        options.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        options.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        options.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        options.Controls.Add(FieldLabel("Volume label"), 0, 0);
        _label.Width = 220;
        _label.MaxLength = 32;
        _label.Anchor = AnchorStyles.Left;
        _label.TextChanged += (_, _) => _labelTouched = true;
        options.Controls.Add(_label, 1, 0);

        _udf.Text = "UDF 1.02";
        _udf.Checked = true;
        _udf.AutoSize = true;
        _udf.Anchor = AnchorStyles.Left;
        _udf.CheckedChanged += (_, _) => _joliet.Enabled = _udf.Checked;
        options.Controls.Add(_udf, 2, 0);

        _joliet.Text = "Joliet (long names)";
        _joliet.Checked = true;
        _joliet.AutoSize = true;
        _joliet.Anchor = AnchorStyles.Left;
        options.Controls.Add(_joliet, 3, 0);

        options.Controls.Add(FieldLabel("Boot image"), 0, 1);
        _boot.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        options.Controls.Add(_boot, 1, 1);
        var browseBoot = new Button { Text = "Browseâ€¦", AutoSize = true };
        browseBoot.Click += (_, _) => PickBoot();
        options.Controls.Add(browseBoot, 2, 1);
        var clearBoot = new Button { Text = "None", AutoSize = true };
        clearBoot.Click += (_, _) => _boot.Text = string.Empty;
        options.Controls.Add(clearBoot, 3, 1);

        var hint = new Label
        {
            AutoSize = true,
            ForeColor = SystemColors.GrayText,
            Text = "Optional El Torito image (etfsboot.com, cdboot.binâ€¦). Leave empty for a plain data disc.",
            Margin = new Padding(0, 0, 0, 4),
        };
        options.Controls.Add(hint, 0, 2);
        options.SetColumnSpan(hint, 4);

        var outputRow = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 3, RowCount = 1, Margin = new Padding(0, 0, 0, 8) };
        outputRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 92));
        outputRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        outputRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        outputRow.Controls.Add(FieldLabel("Save as"), 0, 0);
        _output.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        outputRow.Controls.Add(_output, 1, 0);
        var browseOut = new Button { Text = "Save asâ€¦", AutoSize = true };
        browseOut.Click += (_, _) => PickOutput();
        outputRow.Controls.Add(browseOut, 2, 0);

        var actionRow = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 3, RowCount = 1 };
        actionRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        actionRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        actionRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _progress.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        _progress.Height = 16;
        _progress.Maximum = 1000;
        actionRow.Controls.Add(_progress, 0, 0);
        _create.Text = "Create ISO";
        _create.AutoSize = true;
        _create.Padding = new Padding(10, 2, 10, 2);
        _create.Enabled = false;
        _create.Click += async (_, _) => await CreateAsync();
        actionRow.Controls.Add(_create, 1, 0);
        _cancel.Text = "Cancel";
        _cancel.AutoSize = true;
        _cancel.Enabled = false;
        _cancel.Click += (_, _) => _cancellation?.Cancel();
        actionRow.Controls.Add(_cancel, 2, 0);

        var footer = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, FlowDirection = FlowDirection.LeftToRight, Margin = new Padding(0, 6, 0, 0) };
        _status.AutoSize = true;
        _status.ForeColor = SystemColors.GrayText;
        _status.Margin = new Padding(2, 3, 12, 0);
        _status.Text = "Ready.";
        _openImage.AutoSize = true;
        _openImage.Visible = false;
        _openImage.Text = "Show the finished image";
        _openImage.LinkClicked += (_, _) =>
        {
            if (_lastImage is null) return;
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", $"/select,\"{_lastImage}\"") { UseShellExecute = true }); }
            catch { }
        };
        footer.Controls.Add(_status);
        footer.Controls.Add(_openImage);

        root.Controls.Add(heading, 0, 0);
        root.Controls.Add(listPanel, 0, 1);
        root.Controls.Add(options, 0, 2);
        root.Controls.Add(outputRow, 0, 3);
        root.Controls.Add(actionRow, 0, 4);
        root.Controls.Add(footer, 0, 5);
        Controls.Add(root);
    }

    private static Label FieldLabel(string text) => new()
    {
        Text = text,
        AutoSize = true,
        Anchor = AnchorStyles.Left,
        Margin = new Padding(0, 6, 6, 0),
    };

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
                info.Exists ? info.Extension.Trim('.').ToUpperInvariant() : "â€”",
            }) { Tag = file });
        }
        _list.EndUpdate();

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
        return $"{_selection.Folders.Count + _selection.Files.Count} item(s) â€” {files} file(s), {FormatSize(bytes)}";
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
            _status.Text = $"Done â€” {Path.GetFileName(full)}, {FormatSize(size)}, label {label}" +
                           (skipped.Count > 0 ? $" ({skipped.Count} unreadable item(s) skipped)" : string.Empty);
            _openImage.Visible = true;
        }
        catch (OperationCanceledException)
        {
            TryDelete(full);
            _status.Text = "Cancelled â€” nothing was kept.";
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
