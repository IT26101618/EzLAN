using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace EzLAN;

public class MainForm : Form
{
    readonly DiscoveryService _discovery = new DiscoveryService();
    readonly List<ShareEntry> _myShares = new List<ShareEntry>();
    readonly List<BlackButton> _buttons = new List<BlackButton>();

    TableLayoutPanel _table;
    Label _pathLabel;
    ListBox _myList;
    ListBox _netList;
    TextBox _log;
    string _selectedPath = "";
    bool _networkPrepared;

    public MainForm()
    {
        Text = "EzLAN";
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(780, 740);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.Black;
        ForeColor = Color.White;
        Font = Theme.Normal;
        DoubleBuffered = true;

        BuildUi();

        Load += OnFormLoad;
        FormClosing += (s, e) => _discovery.Dispose();
    }

    // ------------------------------------------------------------------
    // UI construction
    // ------------------------------------------------------------------

    void BuildUi()
    {
        // Everything lives inside the background layer's root control.
        Control root = BackgroundSettings.Current.CreateRoot();
        Controls.Add(root);

        _table = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            BackColor = Color.Transparent,
            Padding = new Padding(24, 16, 24, 16),
            AutoScroll = true
        };
        _table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        root.Controls.Add(_table);

        var header = new TableLayoutPanel
        {
            ColumnCount = 2,
            RowCount = 1,
            AutoSize = true,
            BackColor = Color.Transparent,
            Margin = new Padding(0)
        };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var titleLabel = MakeLabel("EzLAN", Theme.Title, new Padding(0));
        titleLabel.Anchor = AnchorStyles.Left;
        header.Controls.Add(titleLabel, 0, 0);

        var coffeeBtn = new BlackButton("Buy me a coffee?")
        {
            Font = new Font("Segoe UI", 9f),
            MinimumSize = new Size(0, 28),
            Padding = new Padding(10, 2, 10, 2),
            Margin = new Padding(0, 6, 0, 0),
            Anchor = AnchorStyles.Top | AnchorStyles.Right
        };
        coffeeBtn.Click += BtnCoffee_Click;
        header.Controls.Add(coffeeBtn, 1, 0);

        AddRow(header);
        AddRow(MakeLabel("Share folders between the PCs on your home network. One click.", Theme.Normal, new Padding(0, 0, 0, 4)));

        // --- Share a folder ---
        AddRow(MakeLabel("SHARE A FOLDER", Theme.Header, new Padding(0, 12, 0, 4)));

        _pathLabel = new Label
        {
            Text = "No folder selected",
            Font = Theme.Normal,
            ForeColor = Color.White,
            BackColor = Color.Transparent,
            AutoSize = false,
            AutoEllipsis = true,
            Height = 26,
            Margin = new Padding(0, 0, 0, 6)
        };
        AddRow(_pathLabel);

        AddRow(MakeRow(
            MakeButton("Select Folder", BtnSelect_Click),
            MakeButton("Share", BtnShare_Click)));

        // --- Shared from this PC ---
        AddRow(MakeLabel("SHARED FROM THIS PC", Theme.Header, new Padding(0, 12, 0, 4)));
        _myList = MakeList();
        AddRow(Outline(_myList, 90));
        AddRow(MakeRow(
            MakeButton("Open Folder", BtnOpenMine_Click),
            MakeButton("Stop Sharing", BtnStop_Click)));

        // --- Folders on the network ---
        AddRow(MakeLabel("FOLDERS ON YOUR NETWORK", Theme.Header, new Padding(0, 12, 0, 4)));
        _netList = MakeList();
        AddRow(Outline(_netList, 110));
        AddRow(MakeRow(
            MakeButton("Find Folders", BtnFind_Click),
            MakeButton("Open", BtnOpenRemote_Click),
            MakeButton("Map as Drive", BtnMap_Click)));

        // --- Log ---
        _log = new TextBox
        {
            Multiline = true,
            ReadOnly = true,
            BackColor = Color.Black,
            ForeColor = Color.White,
            BorderStyle = BorderStyle.None,
            ScrollBars = ScrollBars.Vertical,
            Font = Theme.Mono
        };
        AddRow(Outline(_log, 90));
    }

    void AddRow(Control c)
    {
        c.Dock = DockStyle.Fill;
        _table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        _table.RowCount = _table.RowStyles.Count;
        _table.Controls.Add(c, 0, _table.RowStyles.Count - 1);
    }

    static Label MakeLabel(string text, Font font, Padding margin)
    {
        return new Label
        {
            Text = text,
            Font = font,
            ForeColor = Color.White,
            BackColor = Color.Transparent,
            AutoSize = true,
            Margin = margin
        };
    }

    static FlowLayoutPanel MakeRow(params Control[] items)
    {
        var row = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false,
            FlowDirection = FlowDirection.LeftToRight,
            BackColor = Color.Transparent,
            Margin = new Padding(0, 0, 0, 4)
        };
        row.Controls.AddRange(items);
        return row;
    }

    BlackButton MakeButton(string text, EventHandler onClick)
    {
        var b = new BlackButton(text);
        b.Click += onClick;
        _buttons.Add(b);
        return b;
    }

    ListBox MakeList()
    {
        var lb = new ListBox
        {
            BackColor = Color.Black,
            ForeColor = Color.White,
            BorderStyle = BorderStyle.None,
            Font = Theme.Normal,
            IntegralHeight = false,
            DrawMode = DrawMode.OwnerDrawFixed,
            ItemHeight = 30
        };
        lb.DrawItem += DrawListItem;
        return lb;
    }

    // White 1px outline around any control.
    static Panel Outline(Control inner, int height)
    {
        inner.Dock = DockStyle.Fill;
        var p = new Panel
        {
            Height = height,
            MinimumSize = new Size(1, height),
            BackColor = Color.White,
            Padding = new Padding(1),
            Margin = new Padding(0, 0, 0, 8)
        };
        p.Controls.Add(inner);
        return p;
    }

    // Black rows with white text. The selected row is inverted (white background, black text).
    void DrawListItem(object sender, DrawItemEventArgs e)
    {
        if (e.Index < 0) return;
        var lb = (ListBox)sender;
        bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;

        using var back = new SolidBrush(selected ? Color.White : Color.Black);
        using var fore = new SolidBrush(selected ? Color.Black : Color.White);
        using var fmt = new StringFormat
        {
            LineAlignment = StringAlignment.Center,
            FormatFlags = StringFormatFlags.NoWrap,
            Trimming = StringTrimming.EllipsisCharacter
        };

        e.Graphics.FillRectangle(back, e.Bounds);
        var rect = new RectangleF(e.Bounds.X + 8, e.Bounds.Y, e.Bounds.Width - 12, e.Bounds.Height);
        e.Graphics.DrawString(lb.Items[e.Index].ToString(), lb.Font, fore, rect, fmt);
    }

    // ------------------------------------------------------------------
    // Startup
    // ------------------------------------------------------------------

    async void OnFormLoad(object sender, EventArgs e)
    {
        try
        {
            Log("Starting EzLAN...");

            // Allow the discovery port BEFORE we listen, so Windows does not show a firewall popup.
            await Task.Run(() =>
            {
                Shell.Run("netsh", "advfirewall", "firewall", "delete", "rule", "name=EzLANDiscovery");
                Shell.Run("netsh", "advfirewall", "firewall", "add", "rule",
                    "name=EzLANDiscovery", "dir=in", "action=allow", "protocol=UDP",
                    "localport=" + Config.DiscoveryPort, "profile=any");
            });

            _discovery.PeersChanged += OnPeersChanged;
            _discovery.Start();

            await RefreshMySharesAsync();
            _ = Task.Run(() => _discovery.SendAnnounce(true));

            Log("Ready. Press Find Folders to search the network.");
        }
        catch (Exception ex)
        {
            Log("Startup problem: " + ex.Message);
        }
    }

    void OnPeersChanged()
    {
        if (IsDisposed || !IsHandleCreated) return;
        try { BeginInvoke(new Action(RefreshNetworkList)); } catch { }
    }

    // ------------------------------------------------------------------
    // Button handlers
    // ------------------------------------------------------------------

    void BtnCoffee_Click(object sender, EventArgs e)
    {
        try { Process.Start(new ProcessStartInfo(Config.SupportUrl) { UseShellExecute = true }); }
        catch (Exception ex) { Log("Could not open link: " + ex.Message); }
    }

    void BtnSelect_Click(object sender, EventArgs e)
    {
        using var dlg = new FolderBrowserDialog
        {
            Description = "Choose the folder you want to share",
            ShowNewFolderButton = true
        };

        if (!string.IsNullOrEmpty(_selectedPath) && Directory.Exists(_selectedPath))
            dlg.SelectedPath = _selectedPath;

        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            _selectedPath = dlg.SelectedPath;
            _pathLabel.Text = _selectedPath;
        }
    }

    async void BtnShare_Click(object sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_selectedPath))
        {
            Log("Choose a folder first (press Select Folder).");
            return;
        }

        SetBusy(true);
        try
        {
            Log("Sharing: " + _selectedPath);
            string shareName = await ShareService.ShareFolderAsync(_selectedPath, Log);

            if (shareName == null)
            {
                Log("Sharing failed. Read the messages above.");
            }
            else
            {
                _networkPrepared = true;
                await RefreshMySharesAsync();
                Log("Done. Shared as \\\\" + Environment.MachineName + "\\" + shareName);
                Log("On the other PCs, open EzLAN and press Find Folders.");
            }
        }
        catch (Exception ex)
        {
            Log("Error: " + ex.Message);
        }
        finally
        {
            SetBusy(false);
        }
    }

    void BtnOpenMine_Click(object sender, EventArgs e)
    {
        if (_myList.SelectedItem is not ShareEntry entry)
        {
            Log("Select one of your shared folders first.");
            return;
        }

        try { Process.Start(new ProcessStartInfo(entry.FolderPath) { UseShellExecute = true }); }
        catch (Exception ex) { Log("Could not open the folder: " + ex.Message); }
    }

    async void BtnStop_Click(object sender, EventArgs e)
    {
        if (_myList.SelectedItem is not ShareEntry entry)
        {
            Log("Select one of your shared folders first.");
            return;
        }

        SetBusy(true);
        try
        {
            await ShareService.StopSharingAsync(entry.Name, Log);
            await RefreshMySharesAsync();
        }
        catch (Exception ex)
        {
            Log("Error: " + ex.Message);
        }
        finally
        {
            SetBusy(false);
        }
    }

    async void BtnFind_Click(object sender, EventArgs e)
    {
        SetBusy(true);
        try
        {
            await ShareService.PrepareNetworkAsync(Log);
            _networkPrepared = true;

            Log("Searching the network...");
            for (int i = 0; i < 3; i++)
            {
                _ = Task.Run(() => _discovery.SendAnnounce(true));
                await Task.Delay(1200);
            }

            RefreshNetworkList();

            if (_netList.Items.Count == 0)
                Log("Nothing found yet. Make sure EzLAN is open on the other PC and a folder is shared there.");
            else
                Log("Found " + _netList.Items.Count + " shared folder(s).");
        }
        catch (Exception ex)
        {
            Log("Error: " + ex.Message);
        }
        finally
        {
            SetBusy(false);
        }
    }

    async void BtnOpenRemote_Click(object sender, EventArgs e)
    {
        if (_netList.SelectedItem is not RemoteShare r)
        {
            Log("Select a folder in the network list first.");
            return;
        }

        SetBusy(true);
        try
        {
            if (!_networkPrepared)
            {
                await ShareService.PrepareNetworkAsync(Log);
                _networkPrepared = true;
            }

            await ShareService.ConnectAsync(r, Log);
            Process.Start(new ProcessStartInfo(@"\\" + r.Ip + "\\" + r.Share) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Log("Error: " + ex.Message);
        }
        finally
        {
            SetBusy(false);
        }
    }

    async void BtnMap_Click(object sender, EventArgs e)
    {
        if (_netList.SelectedItem is not RemoteShare r)
        {
            Log("Select a folder in the network list first.");
            return;
        }

        SetBusy(true);
        try
        {
            if (!_networkPrepared)
            {
                await ShareService.PrepareNetworkAsync(Log);
                _networkPrepared = true;
            }

            string drive = await ShareService.MapDriveAsync(r, Log);
            if (drive != null)
                Process.Start(new ProcessStartInfo(drive + "\\") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Log("Error: " + ex.Message);
        }
        finally
        {
            SetBusy(false);
        }
    }

    // ------------------------------------------------------------------
    // Helpers
    // ------------------------------------------------------------------

    async Task RefreshMySharesAsync()
    {
        var list = await ShareService.GetMySharesAsync();

        _myShares.Clear();
        _myShares.AddRange(list);

        _myList.BeginUpdate();
        _myList.Items.Clear();
        foreach (var s in _myShares) _myList.Items.Add(s);
        _myList.EndUpdate();

        _discovery.SetLocalShares(_myShares.Select(s => s.Name));
        _ = Task.Run(() => _discovery.SendAnnounce(false));
    }

    void RefreshNetworkList()
    {
        string selectedKey = (_netList.SelectedItem as RemoteShare)?.Key;

        _netList.BeginUpdate();
        _netList.Items.Clear();
        foreach (var peer in _discovery.GetPeers().OrderBy(p => p.Host))
            foreach (var share in peer.Shares)
                _netList.Items.Add(new RemoteShare { Host = peer.Host, Ip = peer.Ip, Share = share });

        if (selectedKey != null)
        {
            for (int i = 0; i < _netList.Items.Count; i++)
            {
                if (((RemoteShare)_netList.Items[i]).Key == selectedKey)
                {
                    _netList.SelectedIndex = i;
                    break;
                }
            }
        }
        _netList.EndUpdate();
    }

    void SetBusy(bool busy)
    {
        foreach (var b in _buttons) b.Enabled = !busy;
        UseWaitCursor = busy;
    }

    // Safe to call from any thread.
    void Log(string message)
    {
        if (IsDisposed) return;

        if (InvokeRequired)
        {
            try { BeginInvoke(new Action<string>(Log), message); } catch { }
            return;
        }

        _log.AppendText("[" + DateTime.Now.ToString("HH:mm:ss") + "] " + message + Environment.NewLine);
    }
}
