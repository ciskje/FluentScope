using System.Diagnostics;
using System.Reflection;
using System.Windows;
using System.Windows.Navigation;

namespace FluentScope;

public partial class AboutWindow : Window
{
    public AboutWindow()
    {
        InitializeComponent();
        Title = Localization.Get("AboutTitle");
        AboutDescText.Text = Localization.Get("AboutDesc");
        AboutTechText.Text = Localization.Get("AboutTech");
        AboutDevText.Text = Localization.Get("AboutDev");
        AboutRoleText.Text = Localization.Get("AboutRole");
        var v = Assembly.GetExecutingAssembly().GetName().Version;
        VersionText.Text = $"Version {v?.ToString() ?? "?"} — .NET {Environment.Version}";
    }

    private void Ok_Click(object sender, RoutedEventArgs e) => Close();

    private void SiteLink_Navigate(object sender, RequestNavigateEventArgs e)
    {
        Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true });
        e.Handled = true;
    }
}
