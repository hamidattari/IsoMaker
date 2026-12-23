namespace IsoMaker;

partial class MainForm
{
    private System.ComponentModel.IContainer components = null;

    protected override void Dispose(bool disposing)
    {
        if (disposing) components?.Dispose();
        base.Dispose(disposing);
    }

    #region Windows Form Designer generated code

    private void InitializeComponent()
    {
        components = new System.ComponentModel.Container();
        _list = new ListView();
        _rowHeight = new ImageList(components);
        _label = new TextBox();
        _udf = new ModernCheckBox();
        _joliet = new ModernCheckBox();
        _boot = new TextBox();
        _output = new TextBox();
        _create = new ModernButton();
        _cancel = new ModernButton();
        _progress = new ModernProgress();
        _status = new Label();
        _openImage = new LinkLabel();
        root = new TableLayoutPanel();
        header = new TableLayoutPanel();
        iconBox = new PictureBox();
        headerText = new TableLayoutPanel();
        title = new Label();
        heading = new Label();
        listCard = new CardPanel();
        listInner = new TableLayoutPanel();
        listButtons = new FlowLayoutPanel();
        addFiles = new ModernButton();
        addFolder = new ModernButton();
        remove = new ModernButton();
        clear = new ModernButton();
        optionsCard = new CardPanel();
        options = new TableLayoutPanel();
        labelVolume = new Label();
        labelBoot = new Label();
        labelBox = new FieldBox();
        bootBox = new FieldBox();
        browseBoot = new ModernButton();
        clearBoot = new ModernButton();
        hint = new Label();
        labelSave = new Label();
        outBox = new FieldBox();
        browseOut = new ModernButton();
        actionRow = new TableLayoutPanel();
        footer = new FlowLayoutPanel();
        root.SuspendLayout();
        header.SuspendLayout();
        headerText.SuspendLayout();
        listCard.SuspendLayout();
        listInner.SuspendLayout();
        listButtons.SuspendLayout();
        optionsCard.SuspendLayout();
        options.SuspendLayout();
        actionRow.SuspendLayout();
        footer.SuspendLayout();
        SuspendLayout();

        // Form
        Text = "IsoMaker — turn files into an ISO";
        MinimumSize = new Size(780, 640);
        Size = new Size(920, 700);
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 9.5f);
        BackColor = Theme.Background;
        ForeColor = Theme.Text;

        // root
        root.Dock = DockStyle.Fill;
        root.ColumnCount = 1;
        root.RowCount = 5;
        root.Padding = new Padding(20, 16, 20, 14);
        root.BackColor = Theme.Background;
        root.Margin = new Padding(0);
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        // header
        header.Dock = DockStyle.Top;
        header.AutoSize = true;
        header.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        header.ColumnCount = 2;
        header.RowCount = 1;
        header.BackColor = Theme.Background;
        header.Margin = new Padding(0, 0, 0, 14);
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        iconBox.Size = new Size(46, 46);
        iconBox.SizeMode = PictureBoxSizeMode.Zoom;
        iconBox.BackColor = Color.Transparent;
        iconBox.Margin = new Padding(0, 2, 14, 0);
        header.Controls.Add(iconBox, 0, 0);

        headerText.AutoSize = true;
        headerText.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        headerText.ColumnCount = 1;
        headerText.RowCount = 2;
        headerText.BackColor = Theme.Background;
        headerText.Anchor = AnchorStyles.Left;
        headerText.Margin = new Padding(0);
        headerText.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        headerText.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        headerText.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        title.AutoSize = true;
        title.Text = "IsoMaker";
        title.Font = new Font("Segoe UI", 15f, FontStyle.Bold);
        title.ForeColor = Theme.Text;
        title.Margin = new Padding(0, 0, 0, 2);
        headerText.Controls.Add(title, 0, 0);

        heading.AutoSize = true;
        heading.ForeColor = Theme.Muted;
        heading.Font = new Font("Segoe UI", 9f);
        heading.Margin = new Padding(0);
        heading.Text = "Drop files or folders here — together they become the contents of the disc.\n" +
                       "A single folder is used as the disc root; several items keep their own names at the root.";
        headerText.Controls.Add(heading, 0, 1);
        header.Controls.Add(headerText, 1, 0);

        // file list card
        listCard.Dock = DockStyle.Fill;
        listCard.Padding = new Padding(10);
        listCard.Margin = new Padding(0, 0, 0, 12);

        listInner.Dock = DockStyle.Fill;
        listInner.ColumnCount = 1;
        listInner.RowCount = 2;
        listInner.BackColor = Theme.Surface;
        listInner.Margin = new Padding(0);
        listInner.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        listInner.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        _rowHeight.ImageSize = new Size(1, 32);
        _list.View = View.Details;
        _list.FullRowSelect = true;
        _list.HeaderStyle = ColumnHeaderStyle.Nonclickable;
        _list.BorderStyle = BorderStyle.None;
        _list.BackColor = Theme.SurfaceAlt;
        _list.ForeColor = Theme.Text;
        _list.Font = new Font("Segoe UI", 9.5f);
        _list.Dock = DockStyle.Fill;
        _list.Margin = new Padding(0);
        _list.OwnerDraw = true;
        _list.SmallImageList = _rowHeight;
        _list.Columns.Add("", 34);
        _list.Columns.Add("Name", 380);
        _list.Columns.Add("Size", 100, HorizontalAlignment.Right);
        _list.Columns.Add("Type", 90);
        listInner.Controls.Add(_list, 0, 0);

        listButtons.Dock = DockStyle.Top;
        listButtons.AutoSize = true;
        listButtons.WrapContents = false;
        listButtons.BackColor = Theme.Surface;
        listButtons.Margin = new Padding(0, 10, 0, 0);

        addFiles.Text = "Add files…";
        addFiles.AutoSize = true;
        addFolder.Text = "Add folder…";
        addFolder.AutoSize = true;
        remove.Text = "Remove";
        remove.AutoSize = true;
        clear.Text = "Clear";
        clear.Kind = ButtonKind.Ghost;
        clear.AutoSize = true;
        listButtons.Controls.AddRange(new Control[] { addFiles, addFolder, remove, clear });
        listInner.Controls.Add(listButtons, 0, 1);
        listCard.Controls.Add(listInner);

        // options card
        optionsCard.Dock = DockStyle.Top;
        optionsCard.AutoSize = true;
        optionsCard.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        optionsCard.Padding = new Padding(14, 12, 14, 12);
        optionsCard.Margin = new Padding(0, 0, 0, 12);

        options.Dock = DockStyle.Top;
        options.AutoSize = true;
        options.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        options.ColumnCount = 4;
        options.RowCount = 4;
        options.BackColor = Theme.Surface;
        options.Margin = new Padding(0);
        options.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 96));
        options.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        options.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        options.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        for (var i = 0; i < 4; i++) options.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        labelVolume.Text = "Volume label";
        labelVolume.AutoSize = true;
        labelVolume.Anchor = AnchorStyles.Left;
        labelVolume.ForeColor = Theme.Muted;
        labelVolume.Font = new Font("Segoe UI", 9f);
        labelVolume.Margin = new Padding(0, 0, 8, 0);
        options.Controls.Add(labelVolume, 0, 0);

        _label.MaxLength = 32;
        labelBox.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        labelBox.Margin = new Padding(0, 0, 12, 10);
        labelBox.Box = _label;
        options.Controls.Add(labelBox, 1, 0);

        _udf.Text = "UDF 1.02";
        _udf.Checked = true;
        _udf.Anchor = AnchorStyles.Left;
        _udf.Margin = new Padding(0, 0, 16, 10);
        options.Controls.Add(_udf, 2, 0);

        _joliet.Text = "Joliet (long names)";
        _joliet.Checked = true;
        _joliet.Anchor = AnchorStyles.Left;
        _joliet.Margin = new Padding(0, 0, 0, 10);
        options.Controls.Add(_joliet, 3, 0);

        labelBoot.Text = "Boot image";
        labelBoot.AutoSize = true;
        labelBoot.Anchor = AnchorStyles.Left;
        labelBoot.ForeColor = Theme.Muted;
        labelBoot.Font = new Font("Segoe UI", 9f);
        labelBoot.Margin = new Padding(0, 0, 8, 0);
        options.Controls.Add(labelBoot, 0, 1);

        bootBox.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        bootBox.Margin = new Padding(0, 0, 12, 10);
        bootBox.Box = _boot;
        options.Controls.Add(bootBox, 1, 1);

        browseBoot.Text = "Browse…";
        browseBoot.AutoSize = true;
        browseBoot.Anchor = AnchorStyles.Left;
        browseBoot.Margin = new Padding(0, 0, 8, 10);
        options.Controls.Add(browseBoot, 2, 1);

        clearBoot.Text = "None";
        clearBoot.AutoSize = true;
        clearBoot.Anchor = AnchorStyles.Left;
        clearBoot.Margin = new Padding(0, 0, 0, 10);
        options.Controls.Add(clearBoot, 3, 1);

        hint.AutoSize = true;
        hint.ForeColor = Theme.Muted;
        hint.Font = new Font("Segoe UI", 8.5f);
        hint.Text = "Optional El Torito image (etfsboot.com, cdboot.bin…). Leave empty for a plain data disc.";
        hint.Margin = new Padding(0, 0, 0, 10);
        options.Controls.Add(hint, 0, 2);
        options.SetColumnSpan(hint, 4);

        labelSave.Text = "Save as";
        labelSave.AutoSize = true;
        labelSave.Anchor = AnchorStyles.Left;
        labelSave.ForeColor = Theme.Muted;
        labelSave.Font = new Font("Segoe UI", 9f);
        labelSave.Margin = new Padding(0, 0, 8, 0);
        options.Controls.Add(labelSave, 0, 3);

        outBox.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        outBox.Margin = new Padding(0, 0, 12, 0);
        outBox.Box = _output;
        options.Controls.Add(outBox, 1, 3);

        browseOut.Text = "Save as…";
        browseOut.AutoSize = true;
        browseOut.Anchor = AnchorStyles.Left;
        browseOut.Margin = new Padding(0);
        options.Controls.Add(browseOut, 2, 3);
        optionsCard.Controls.Add(options);

        // progress and actions
        actionRow.Dock = DockStyle.Top;
        actionRow.AutoSize = true;
        actionRow.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        actionRow.ColumnCount = 3;
        actionRow.RowCount = 1;
        actionRow.BackColor = Theme.Background;
        actionRow.Margin = new Padding(0, 0, 0, 10);
        actionRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        actionRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        actionRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        _progress.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        _progress.Maximum = 1000;
        _progress.Margin = new Padding(0, 12, 0, 12);
        actionRow.Controls.Add(_progress, 0, 0);

        _create.Text = "Create ISO";
        _create.Kind = ButtonKind.Primary;
        _create.AutoSize = true;
        _create.Enabled = false;
        _create.Margin = new Padding(12, 0, 0, 0);
        actionRow.Controls.Add(_create, 1, 0);

        _cancel.Text = "Cancel";
        _cancel.AutoSize = true;
        _cancel.Enabled = false;
        _cancel.Margin = new Padding(8, 0, 0, 0);
        actionRow.Controls.Add(_cancel, 2, 0);

        // footer
        footer.Dock = DockStyle.Top;
        footer.AutoSize = true;
        footer.WrapContents = false;
        footer.BackColor = Theme.Background;
        footer.Margin = new Padding(0);

        _status.AutoSize = true;
        _status.ForeColor = Theme.Muted;
        _status.Font = new Font("Segoe UI", 9f);
        _status.Margin = new Padding(2, 4, 14, 0);
        _status.Text = "Ready.";
        footer.Controls.Add(_status);

        _openImage.AutoSize = true;
        _openImage.Visible = false;
        _openImage.Text = "Show the finished image";
        _openImage.Font = new Font("Segoe UI", 9f);
        _openImage.LinkColor = Theme.Accent;
        _openImage.ActiveLinkColor = Theme.AccentHover;
        _openImage.VisitedLinkColor = Theme.Accent;
        _openImage.LinkBehavior = LinkBehavior.HoverUnderline;
        footer.Controls.Add(_openImage);

        root.Controls.Add(header, 0, 0);
        root.Controls.Add(listCard, 0, 1);
        root.Controls.Add(optionsCard, 0, 2);
        root.Controls.Add(actionRow, 0, 3);
        root.Controls.Add(footer, 0, 4);
        Controls.Add(root);

        root.ResumeLayout(false);
        root.PerformLayout();
        header.ResumeLayout(false);
        header.PerformLayout();
        headerText.ResumeLayout(false);
        headerText.PerformLayout();
        listCard.ResumeLayout(false);
        listInner.ResumeLayout(false);
        listInner.PerformLayout();
        listButtons.ResumeLayout(false);
        listButtons.PerformLayout();
        optionsCard.ResumeLayout(false);
        options.ResumeLayout(false);
        options.PerformLayout();
        actionRow.ResumeLayout(false);
        actionRow.PerformLayout();
        footer.ResumeLayout(false);
        footer.PerformLayout();
        ResumeLayout(false);
    }

    #endregion

    private TableLayoutPanel root;
    private TableLayoutPanel header;
    private PictureBox iconBox;
    private TableLayoutPanel headerText;
    private Label title;
    private Label heading;
    private CardPanel listCard;
    private TableLayoutPanel listInner;
    private FlowLayoutPanel listButtons;
    private ModernButton addFiles;
    private ModernButton addFolder;
    private ModernButton remove;
    private ModernButton clear;
    private ListView _list;
    private ImageList _rowHeight;
    private CardPanel optionsCard;
    private TableLayoutPanel options;
    private Label labelVolume;
    private TextBox _label;
    private FieldBox labelBox;
    private ModernCheckBox _udf;
    private ModernCheckBox _joliet;
    private Label labelBoot;
    private TextBox _boot;
    private FieldBox bootBox;
    private ModernButton browseBoot;
    private ModernButton clearBoot;
    private Label hint;
    private Label labelSave;
    private TextBox _output;
    private FieldBox outBox;
    private ModernButton browseOut;
    private TableLayoutPanel actionRow;
    private ModernProgress _progress;
    private ModernButton _create;
    private ModernButton _cancel;
    private FlowLayoutPanel footer;
    private Label _status;
    private LinkLabel _openImage;
}
