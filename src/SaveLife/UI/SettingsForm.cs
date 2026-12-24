using System.Globalization;
using SaveLife.Models;

namespace SaveLife.UI;

/// <summary>设置窗口：编辑间隔、工作时段、提醒列表、弹窗选项与开机自启。</summary>
internal sealed class SettingsForm : Form
{
    private static readonly Font UiFont = new("Microsoft YaHei UI", 9f);

    private readonly DateTimePicker _startPicker = new();
    private readonly DateTimePicker _endPicker = new();
    private readonly CheckBox _soundCheck = new();
    private readonly NumericUpDown _autoClose = new();
    private readonly ListView _list = new();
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
        Font = UiFont;

        BuildBasicGroup(config);
        BuildListGroup();
        BuildFooter(autoStartEnabled);
    }

    /// <summary>保存后由调用方读取：新的配置。</summary>
    public AppConfig ResultConfig { get; private set; } = new();

    /// <summary>保存后由调用方读取：开机自启开关。</summary>
    public bool ResultAutoStart { get; private set; }

    private void BuildBasicGroup(AppConfig config)
    {
        var group = new GroupBox
        {
            Text = "基本设置",
            Location = new Point(16, 12),
            Size = new Size(468, 150),
        };

        group.Controls.Add(MakeLabel("工作时段", 16, 34));
        ConfigureTimePicker(_startPicker, 100, 30);
        _startPicker.Value = ParseTimeOrDefault(config.WindowStart, new TimeOnly(9, 0));
        group.Controls.Add(_startPicker);

        group.Controls.Add(MakeLabel("至", 200, 34));
        ConfigureTimePicker(_endPicker, 236, 30);
        _endPicker.Value = ParseTimeOrDefault(config.WindowEnd, new TimeOnly(18, 0));
        group.Controls.Add(_endPicker);

        _soundCheck.Text = "弹窗播放提示音";
        _soundCheck.Location = new Point(16, 82);
        _soundCheck.AutoSize = true;
        _soundCheck.Checked = config.PopupSoundEnabled;
        group.Controls.Add(_soundCheck);

        group.Controls.Add(MakeLabel("自动关闭（秒，0=手动）", 210, 84));
        _autoClose.Location = new Point(392, 80);
        _autoClose.Size = new Size(60, 24);
        _autoClose.Minimum = 0;
        _autoClose.Maximum = 3600;
        _autoClose.Value = Math.Clamp(config.PopupAutoCloseSeconds, 0, 3600);
        group.Controls.Add(_autoClose);

        Controls.Add(group);
    }

    private void BuildListGroup()
    {
        var group = new GroupBox
        {
            Text = "提醒列表",
            Location = new Point(16, 172),
            Size = new Size(468, 306),
        };

        _list.Location = new Point(16, 26);
        _list.Size = new Size(436, 224);
        _list.View = View.Details;
        _list.FullRowSelect = true;
        _list.MultiSelect = false;
        _list.HideSelection = false;
        _list.Columns.Add("动作", 72);
        _list.Columns.Add("文案", 168);
        _list.Columns.Add("地址", 130);
        _list.Columns.Add("间隔(分)", 62);
        _list.DoubleClick += (_, _) => EditSelected();
        group.Controls.Add(_list);

        group.Controls.Add(MakeButton("添加", 16, 262, AddItem));
        group.Controls.Add(MakeButton("编辑", 100, 262, EditSelected));
        group.Controls.Add(MakeButton("删除", 184, 262, DeleteSelected));
        group.Controls.Add(MakeButton("上移", 268, 262, () => MoveSelected(-1)));
        group.Controls.Add(MakeButton("下移", 352, 262, () => MoveSelected(1)));

        Controls.Add(group);
        RefreshList(-1);
    }

    private void BuildFooter(bool autoStartEnabled)
    {
        _autoStartCheck.Text = "开机自启（登录时启动）";
        _autoStartCheck.Location = new Point(16, 492);
        _autoStartCheck.AutoSize = true;
        _autoStartCheck.Checked = autoStartEnabled;
        Controls.Add(_autoStartCheck);

        var save = new Button
        {
            Text = "保存",
            Location = new Point(288, 522),
            Size = new Size(90, 32),
        };
        save.Click += (_, _) => Save();
        Controls.Add(save);

        var cancel = new Button
        {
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
    };

    private static Button MakeButton(string text, int x, int y, Action onClick)
    {
        var button = new Button
        {
            Text = text,
            Location = new Point(x, y),
            Size = new Size(76, 28),
        };
        button.Click += (_, _) => onClick();
        return button;
    }

    private static void ConfigureTimePicker(DateTimePicker picker, int x, int y)
    {
        picker.Format = DateTimePickerFormat.Custom;
        picker.CustomFormat = "HH:mm";
        picker.ShowUpDown = true;
        picker.Location = new Point(x, y);
        picker.Size = new Size(90, 24);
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
    private static readonly Font UiFont = new("Microsoft YaHei UI", 9f);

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
        Font = UiFont;

        Controls.Add(new Label { Text = "动作类型", Location = new Point(16, 20), AutoSize = true });
        _action.Location = new Point(120, 16);
        _action.Size = new Size(260, 24);
        _action.DropDownStyle = ComboBoxStyle.DropDownList;
        _action.Items.AddRange(new object[] { "弹窗", "打开网页" });
        _action.SelectedIndexChanged += (_, _) => UpdateUrlEnabled();
        Controls.Add(_action);

        Controls.Add(new Label { Text = "文案", Location = new Point(16, 64), AutoSize = true });
        _text.Location = new Point(120, 60);
        _text.Size = new Size(260, 24);
        Controls.Add(_text);

        Controls.Add(new Label { Text = "地址", Location = new Point(16, 108), AutoSize = true });
        _url.Location = new Point(120, 104);
        _url.Size = new Size(260, 24);
        _url.PlaceholderText = "网页 URL 或本地文件/页面路径";
        Controls.Add(_url);

        Controls.Add(new Label { Text = "间隔（分钟）", Location = new Point(16, 152), AutoSize = true });
        _interval.Location = new Point(120, 148);
        _interval.Size = new Size(80, 24);
        _interval.Minimum = 1;
        _interval.Maximum = 600;
        Controls.Add(_interval);

        var ok = new Button { Text = "确定", Location = new Point(190, 200), Size = new Size(90, 30) };
        ok.Click += (_, _) => Confirm();
        Controls.Add(ok);

        var cancel = new Button { Text = "取消", Location = new Point(290, 200), Size = new Size(90, 30), DialogResult = DialogResult.Cancel };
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
