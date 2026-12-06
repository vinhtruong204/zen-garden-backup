namespace ZenGardenBackup.UI;

/// <summary>Simple filterable list for choosing an installed package.</summary>
public sealed class PackagePicker : Form
{
    readonly ListBox _list = new() { Dock = DockStyle.Fill, IntegralHeight = false };
    readonly TextBox _filter = new() { Dock = DockStyle.Top };
    readonly List<string> _all;

    public string? Selected { get; private set; }

    public PackagePicker(List<string> packages)
    {
        _all = packages;
        Text = "Installed packages";
        Size = new Size(520, 560);
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = MaximizeBox = false;

        _filter.PlaceholderText = "type to filter...";
        _filter.TextChanged += (_, _) => Populate(_filter.Text);

        _list.DoubleClick += (_, _) => Accept();

        var ok = new Button { Text = "OK", Dock = DockStyle.Right, Width = 90, DialogResult = DialogResult.None };
        ok.Click += (_, _) => Accept();
        var cancel = new Button { Text = "Cancel", Dock = DockStyle.Right, Width = 90, DialogResult = DialogResult.Cancel };

        var bottom = new Panel { Dock = DockStyle.Bottom, Height = 40, Padding = new Padding(6) };
        bottom.Controls.Add(ok);
        bottom.Controls.Add(cancel);

        Controls.Add(_list);
        Controls.Add(_filter);
        Controls.Add(bottom);
        CancelButton = cancel;

        Populate("");
    }

    void Populate(string filter)
    {
        _list.BeginUpdate();
        _list.Items.Clear();
        foreach (var p in _all)
            if (filter.Length == 0 || p.Contains(filter, StringComparison.OrdinalIgnoreCase))
                _list.Items.Add(p);
        _list.EndUpdate();
    }

    void Accept()
    {
        if (_list.SelectedItem is string s) { Selected = s; DialogResult = DialogResult.OK; Close(); }
    }
}
