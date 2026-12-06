using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Opsis.UI.Wpf;
using Xunit;

namespace Hellenika.Tests;

public sealed class SharedWpfIntegrationTests
{
    [Fact]
    public void FrozenLibraryLoadsHeritageResourcesOnSta()
    {
        Exception? error = null;
        var thread = new System.Threading.Thread(() =>
        {
            try
            {
                var asm = typeof(ThemeScope).Assembly;
                Assert.Equal("Opsis.UI.Wpf", asm.GetName().Name);
                Assert.Equal(new Version(0,6,1,0), asm.GetName().Version);
                var host = new Border();
                using var scope = new ThemeScope(host, "heritage-light");
                Assert.IsAssignableFrom<Brush>(host.FindResource("OpsisReadableMutedBrush"));
                var style = Assert.IsType<Style>(host.FindResource("OpsisWpfPrimaryButton"));
                host.Child = new Button { Style = style, Content = "Ανάγνωση" };
                host.Measure(new Size(400,200));
                host.Arrange(new Rect(0,0,400,200));
                host.UpdateLayout();
                scope.Apply("heritage-dark");
                Assert.IsAssignableFrom<Brush>(host.FindResource("OpsisFocusBrush"));
            }
            catch (Exception ex) { error = ex; }
        });
        thread.SetApartmentState(System.Threading.ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(30)), "WPF test timed out");
        Assert.Null(error);
    }
}
