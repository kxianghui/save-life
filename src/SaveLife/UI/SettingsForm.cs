using System.Globalization;
using SaveLife.Models;
using SaveLife.UI.Theme;

namespace SaveLife.UI;

/// <summary>设置窗口：编辑间隔、工作时段、提醒列表、弹窗选项与开机自启。</summary>
internal sealed class SettingsForm : Form
{
    private readonly DateTimePicker _startPicker = new();
    private readonly DateTimePicker _endPicker = new();
    private readonly CheckBox _soundCheck = new();
    private readonly NumericUpDown _autoClose = new();
    private readonly BufferedListView _list = new();
    private readonly CheckBox _autoStartCheck = new();

    private readonly List<ReminderItem> _items;

    public SettingsForm(AppConfig config, bool autoStartEnabled)
    {
        _items = config.Items.Select(Clone).ToList();

        Text = "保存生活 - 设置";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(500, 570);
        Font = Tokens.UiFont;
        BackColor = Tokens.FormBack;

        BuildBasicGroup(config);
        BuildListGroup();
        BuildFooter(autoStartEnabled);
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        // 列表在构造函数中添加项时尚未完成 DPI 缩放/列布局，首绘只画首列子项。
        // 推迟一个消息循环后在列宽已最终确定时整表重绘，强制所有列触发 DrawSubItem，
        // 否则需鼠标划过才显示子项文字。
        BeginInvoke(new Action(() => _list.Refresh()));
    }

    /// <summary>保存后由调用方读取：新的配置。</summary>
    public AppConfig ResultConfig { get; private set; } = new();

    /// <summary>保存后由调用方读取：开机自启开关。</summary>
    public bool ResultAutoStart { get; private set; }

    private void BuildBasicGroup(AppConfig config)
    {
        var card = new CardPanel
        {
            HeaderText = "基本设置",
            Location = new Point(16, 12),
            Size = new Size(468, 150),
        };

        card.Controls.Add(MakeLabel("工作时段", 16, 44));
        ConfigureTimePicker(_startPicker, 100, 40);
        _startPicker.Value = ParseTimeOrDefault(config.WindowStart, new TimeOnly(9, 0));
        card.Controls.Add(_startPicker);

        card.Controls.Add(MakeLabel("至", 200, 44));
        ConfigureTimePicker(_endPicker, 236, 40);
        _endPicker.Value = ParseTimeOrDefault(config.WindowEnd, new TimeOnly(18, 0));
        card.Controls.Add(_endPicker);

        _soundCheck.Text = "弹窗播放提示音";
        _soundCheck.Location = new Point(16, 92);
        _soundCheck.AutoSize = true;
        _soundCheck.ForeColor = Tokens.Text;
        _soundCheck.BackColor = Tokens.CardBack;
        _soundCheck.Checked = config.PopupSoundEnabled;
        card.Controls.Add(_soundCheck);

        card.Controls.Add(MakeLabel("自动关闭（秒，0=手动）", 210, 94));
        _autoClose.Location = new Point(392, 90);
        _autoClose.Size = new Size(60, 26);
        StyleInput(_autoClose);
        _autoClose.Minimum = 0;
        _autoClose.Maximum = 3600;
        _autoClose.Value = Math.Clamp(config.PopupAutoCloseSeconds, 0, 3600);
        card.Controls.Add(_autoClose);

        Controls.Add(card);
    }

    private void BuildListGroup()
    {
        var card = new CardPanel
        {
            HeaderText = "提醒列表",
            Location = new Point(16, 172),
            Size = new Size(468, 306),
        };

        _list.Location = new Point(16, 34);
        _list.Size = new Size(436, 214);
        _list.View = View.Details;
        _list.FullRowSelect = true;
        _list.MultiSelect = false;
        _list.HideSelection = false;
        _list.BorderStyle = BorderStyle.None;
        _list.BackColor = Tokens.CardBack;
        _list.ForeColor = Tokens.Text;
        _list.OwnerDraw = true;
        _list.DrawColumnHeader += OnListDrawColumnHeader;
        _list.DrawItem += OnListDrawItem;
        _list.DrawSubItem += OnListDrawSubItem;
        _list.Columns.Add("动作", 72);
        _list.Columns.Add("文案", 168);
        _list.Columns.Add("地址", 130);
        _list.Columns.Add("间隔(分)", 62);
        _list.DoubleClick += (_, _) => EditSelected();
        card.Controls.Add(_list);

        card.Controls.Add(MakeButton("添加", 16, 268, AddItem));
        card.Controls.Add(MakeButton("编辑", 100, 268, EditSelected));
        card.Controls.Add(MakeButton("删除", 184, 268, DeleteSelected));
        card.Controls.Add(MakeButton("上移", 268, 268, () => MoveSelected(-1)));
        card.Controls.Add(MakeButton("下移", 352, 268, () => MoveSelected(1)));

        Controls.Add(card);
        RefreshList(-1);
    }

    // 单元格文字左右内边距（表头与内容共用，保证列头与内容左边缘对齐）。
    private const int RowTextInset = 10;

    // 间隔列为纯数字，右对齐；其余列左对齐。
    private static TextFormatFlags ColumnAlign(int columnIndex) =>
        columnIndex == 3 ? TextFormatFlags.Right : TextFormatFlags.Left;

    private static Rectangle CellTextRect(Rectangle bounds) =>
        new(bounds.X + RowTextInset, bounds.Y, Math.Max(0, bounds.Width - RowTextInset * 2), bounds.Height);

    private static void OnListDrawColumnHeader(object? sender, DrawListViewColumnHeaderEventArgs e)
    {
        using (var background = new SolidBrush(Tokens.CardBack))
        {
            e.Graphics.FillRectangle(background, e.Bounds);
        }

        TextRenderer.DrawText(
            e.Graphics,
            e.Header?.Text ?? "",
            Tokens.HeaderFont,
            CellTextRect(e.Bounds),
            Tokens.Muted,
            ColumnAlign(e.ColumnIndex) | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);

        // 表头下边线整列铺满（不内缩），相邻列首尾相接成一条连续直线，避免分段"凹凸"感。
        using var pen = new Pen(Tokens.Border);
        var y = e.Bounds.Bottom - 1;
        e.Graphics.DrawLine(pen, e.Bounds.Left, y, e.Bounds.Right - 1, y);
    }

    private static void OnListDrawItem(object? sender, DrawListViewItemEventArgs e)
    {
        // 整行背景交由每列的 DrawSubItem 自绘。这里若再填充整行，遇到只重绘 DrawItem
        // 的场景（如鼠标移入触发重绘）会覆盖已画好的子项文字，表现为文字"消失"。
        e.DrawDefault = false;
    }

    private static void OnListDrawSubItem(object? sender, DrawListViewSubItemEventArgs e)
    {
        // 用 e.Item.Selected 判断选中（owner-draw 子项里 e.ItemState 不可靠）。
        var selected = e.Item?.Selected == true;
        using (var background = new SolidBrush(selected ? Tokens.SelectedBack : Tokens.CardBack))
        {
            e.Graphics.FillRectangle(background, e.Bounds);
        }

        TextRenderer.DrawText(
            e.Graphics,
            e.SubItem?.Text ?? "",
            Tokens.UiFont,
            CellTextRect(e.Bounds),
            Tokens.Text,
            ColumnAlign(e.ColumnIndex) | TextFormatFlags.VerticalCenter |
            TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
    }

    private void BuildFooter(bool autoStartEnabled)
    {
        _autoStartCheck.Text = "开机自启（登录时启动）";
        _autoStartCheck.Location = new Point(16, 492);
        _autoStartCheck.AutoSize = true;
        _autoStartCheck.ForeColor = Tokens.Text;
        _autoStartCheck.BackColor = Tokens.FormBack;
        _autoStartCheck.Checked = autoStartEnabled;
        Controls.Add(_autoStartCheck);

        var save = new ThemeButton
        {
            Kind = ThemeButtonKind.Primary,
            SurfaceColor = Tokens.FormBack,
            Text = "保存",
            Location = new Point(288, 522),
            Size = new Size(90, 32),
        };
        save.Click += (_, _) => Save();
        Controls.Add(save);

        var cancel = new ThemeButton
        {
            Kind = ThemeButtonKind.Secondary,
            SurfaceColor = Tokens.FormBack,
            Text = "取消",
            Location = new Point(388, 522),
            Size = new Size(90, 32),
            DialogResult = DialogResult.Cancel,
        };
        Controls.Add(cancel);

        CancelButton = cancel;
        AcceptButton = save;
    }

    private void AddItem()
    {
        using var editor = new ItemEditorForm(null);
        if (editor.ShowDialog(this) == DialogResult.OK && editor.Result is not null)
        {
            _items.Add(editor.Result);
            RefreshList(_items.Count - 1);
        }
    }

    private void EditSelected()
    {
        var index = SelectedIndex();
        if (index < 0)
        {
            return;
        }

        using var editor = new ItemEditorForm(Clone(_items[index]));
        if (editor.ShowDialog(this) == DialogResult.OK && editor.Result is not null)
        {
            _items[index] = editor.Result;
            RefreshList(index);
        }
    }

    private void DeleteSelected()
    {
        var index = SelectedIndex();
        if (index < 0)
        {
            return;
        }

        _items.RemoveAt(index);
        RefreshList(Math.Min(index, _items.Count - 1));
    }

    private void MoveSelected(int delta)
    {
        var index = SelectedIndex();
        var target = index + delta;
        if (index < 0 || target < 0 || target >= _items.Count)
        {
            return;
        }

        (_items[index], _items[target]) = (_items[target], _items[index]);
        RefreshList(target);
    }

    private void Save()
    {
        var config = new AppConfig
        {
            WindowStart = _startPicker.Value.ToString("HH:mm", CultureInfo.InvariantCulture),
            WindowEnd = _endPicker.Value.ToString("HH:mm", CultureInfo.InvariantCulture),
            PopupAutoCloseSeconds = (int)_autoClose.Value,
            PopupSoundEnabled = _soundCheck.Checked,
            Items = _items.Select(Clone).ToList(),
        };

        if (!config.TryValidate(out var error))
        {
            MessageBox.Show(this, error, "无法保存", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        ResultConfig = config;
        ResultAutoStart = _autoStartCheck.Checked;
        DialogResult = DialogResult.OK;
        Close();
    }

    private void RefreshList(int selectIndex)
    {
        _list.BeginUpdate();
        _list.Items.Clear();
        foreach (var item in _items)
        {
            var row = new ListViewItem(item.Action == ReminderAction.OpenUrl ? "打开网页" : "弹窗");
            row.SubItems.Add(item.Text);
            row.SubItems.Add(item.TargetUrl ?? "");
            row.SubItems.Add(item.IntervalMinutes.ToString(CultureInfo.InvariantCulture));
            _list.Items.Add(row);
        }

        _list.EndUpdate();

        if (_list.IsHandleCreated)
        {
            _list.Invalidate(true);
        }

        if (selectIndex >= 0 && selectIndex < _list.Items.Count)
        {
            _list.Items[selectIndex].Selected = true;
            _list.Items[selectIndex].Focused = true;
            _list.EnsureVisible(selectIndex);
        }
    }

    private int SelectedIndex() => _list.SelectedIndices.Count > 0 ? _list.SelectedIndices[0] : -1;

    private static ReminderItem Clone(ReminderItem item) => new()
    {
        Text = item.Text,
        Action = item.Action,
        TargetUrl = item.TargetUrl,
        IntervalMinutes = item.IntervalMinutes,
    };

    private static Label MakeLabel(string text, int x, int y) => new()
    {
        Text = text,
        Location = new Point(x, y),
        AutoSize = true,
        ForeColor = Tokens.Muted,
        BackColor = Tokens.CardBack,
    };

    private static ThemeButton MakeButton(string text, int x, int y, Action onClick)
    {
        var button = new ThemeButton
        {
            Kind = ThemeButtonKind.Secondary,
            Text = text,
            Location = new Point(x, y),
            Size = new Size(76, 30),
        };
        button.Click += (_, _) => onClick();
        return button;
    }

    private static void StyleInput(Control control)
    {
        control.BackColor = Tokens.CardBack;
        control.ForeColor = Tokens.Text;
        control.Font = Tokens.UiFont;
    }

    private static void ConfigureTimePicker(DateTimePicker picker, int x, int y)
    {
        picker.Format = DateTimePickerFormat.Custom;
        picker.CustomFormat = "HH:mm";
        picker.ShowUpDown = true;
        picker.Location = new Point(x, y);
        picker.Size = new Size(90, 24);
        picker.BackColor = Tokens.CardBack;
        picker.ForeColor = Tokens.Text;
        picker.Font = Tokens.UiFont;
    }

    private static DateTime ParseTimeOrDefault(string? text, TimeOnly fallback)
    {
        var time = AppConfig.TryParseWindow(text, out var parsed) ? parsed : fallback;
        return DateTime.Today + time.ToTimeSpan();
    }
}

/// <summary>新增/编辑单条提醒的模态对话框。</summary>
internal sealed class ItemEditorForm : Form
{
    private readonly ComboBox _action = new();
    private readonly TextBox _text = new();
    private readonly TextBox _url = new();
    private readonly NumericUpDown _interval = new();

    public ItemEditorForm(ReminderItem? existing)
    {
        Text = existing is null ? "添加提醒" : "编辑提醒";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(400, 250);
        Font = Tokens.UiFont;
        BackColor = Tokens.FormBack;

        Controls.Add(MakeEditorLabel("动作类型", 16, 20));
        _action.Location = new Point(120, 16);
        _action.Size = new Size(260, Tokens.ControlHeight);
        _action.DropDownStyle = ComboBoxStyle.DropDownList;
        _action.Items.AddRange(new object[] { "弹窗", "打开网页" });
        _action.SelectedIndexChanged += (_, _) => UpdateUrlEnabled();
        StyleInput(_action);
        Controls.Add(_action);

        Controls.Add(MakeEditorLabel("文案", 16, 64));
        _text.Location = new Point(120, 60);
        _text.Size = new Size(260, Tokens.ControlHeight);
        _text.BorderStyle = BorderStyle.FixedSingle;
        StyleInput(_text);
        Controls.Add(_text);

        Controls.Add(MakeEditorLabel("地址", 16, 108));
        _url.Location = new Point(120, 104);
        _url.Size = new Size(260, Tokens.ControlHeight);
        _url.PlaceholderText = "网页 URL 或本地文件/页面路径";
        _url.BorderStyle = BorderStyle.FixedSingle;
        StyleInput(_url);
        Controls.Add(_url);

        Controls.Add(MakeEditorLabel("间隔（分钟）", 16, 152));
        _interval.Location = new Point(120, 150);
        _interval.Size = new Size(80, 26);
        _interval.Minimum = 1;
        _interval.Maximum = 600;
        StyleInput(_interval);
        Controls.Add(_interval);

        var ok = new ThemeButton { Kind = ThemeButtonKind.Primary, SurfaceColor = Tokens.FormBack, Text = "确定", Location = new Point(190, 200), Size = new Size(90, 30) };
        ok.Click += (_, _) => Confirm();
        Controls.Add(ok);

        var cancel = new ThemeButton { Kind = ThemeButtonKind.Secondary, SurfaceColor = Tokens.FormBack, Text = "取消", Location = new Point(290, 200), Size = new Size(90, 30), DialogResult = DialogResult.Cancel };
        Controls.Add(cancel);

        AcceptButton = ok;
        CancelButton = cancel;

        if (existing is not null)
        {
            _action.SelectedIndex = existing.Action == ReminderAction.OpenUrl ? 1 : 0;
            _text.Text = existing.Text;
            _url.Text = existing.TargetUrl ?? "";
            _interval.Value = Math.Clamp(existing.IntervalMinutes <= 0 ? 45 : existing.IntervalMinutes, 1, 600);
        }
        else
        {
            _action.SelectedIndex = 0;
            _interval.Value = 45;
        }

        UpdateUrlEnabled();
    }

    public ReminderItem? Result { get; private set; }

    private bool IsOpenUrl => _action.SelectedIndex == 1;

    private void UpdateUrlEnabled() => _url.Enabled = IsOpenUrl;

    private static Label MakeEditorLabel(string text, int x, int y) => new()
    {
        Text = text,
        Location = new Point(x, y),
        AutoSize = true,
        ForeColor = Tokens.Muted,
        BackColor = Tokens.FormBack,
    };

    private static void StyleInput(Control control)
    {
        control.BackColor = Tokens.CardBack;
        control.ForeColor = Tokens.Text;
        control.Font = Tokens.UiFont;
    }

    private void Confirm()
    {
        var text = _text.Text.Trim();
        if (text.Length == 0)
        {
            MessageBox.Show(this, "文案不能为空。", "无法保存", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        string? url = null;
        if (IsOpenUrl)
        {
            url = _url.Text.Trim();
            if (url.Length == 0)
            {
                MessageBox.Show(this, "“打开网页”必须填写地址。", "无法保存", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
        }

        Result = new ReminderItem
        {
            Text = text,
            Action = IsOpenUrl ? ReminderAction.OpenUrl : ReminderAction.Popup,
            TargetUrl = url,
            IntervalMinutes = (int)_interval.Value,
        };

        DialogResult = DialogResult.OK;
        Close();
    }
}
