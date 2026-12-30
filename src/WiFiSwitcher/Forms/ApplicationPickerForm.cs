using WiFiSwitcher.Controls;
using WiFiSwitcher.Infrastructure.Windows;
using WiFiSwitcher.Models;

namespace WiFiSwitcher.Forms;

internal sealed class ApplicationPickerForm : Form
{
    private readonly ListBox applications = new() { Dock = DockStyle.Fill, HorizontalScrollbar = true, IntegralHeight = false };
    internal ForegroundApplication? SelectedApplication => applications.SelectedItem as ForegroundApplication;

    internal ApplicationPickerForm()
    {
        Text = "Pilih aplikasi yang sedang berjalan";
        Icon = AppBranding.Icon;
        Font = new Font("Segoe UI", 10);
        BackColor = Theme.Background;
        ForeColor = Theme.Text;
        Size = new Size(800, 400);
        MinimumSize = new Size(600, 300);
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        MinimizeBox = false;
        MaximizeBox = false;
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(16), ColumnCount = 1, RowCount = 3 };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        layout.Controls.Add(Theme.Label("Pilih jendela aplikasi, atau gunakan Browse .exe di Pengaturan."), 0, 0);
        applications.BackColor = Theme.Surface;
        applications.ForeColor = Theme.Text;
        applications.AccessibleName = "Aplikasi dengan jendela yang terlihat";
        layout.Controls.Add(applications, 0, 1);
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill };
        var refresh = Theme.Button("Refresh aplikasi", 145);
        refresh.Click += (_, _) => RefreshApplications();
        var select = Theme.Button("Pilih");
        select.Click += (_, _) => { if (SelectedApplication is not null) { DialogResult = DialogResult.OK; Close(); } };
        applications.DoubleClick += (_, _) => select.PerformClick();
        var cancel = Theme.Button("Batal");
        cancel.DialogResult = DialogResult.Cancel;
        actions.Controls.AddRange([refresh, select, cancel]);
        layout.Controls.Add(actions, 0, 2);
        Controls.Add(layout);
        AcceptButton = select;
        CancelButton = cancel;
        Theme.Apply(this);
        Shown += (_, _) => { Theme.Apply(this); RefreshApplications(); };
    }

    private void RefreshApplications()
    {
        applications.DataSource = ForegroundWindowMonitor.DiscoverApplications();
    }
}
