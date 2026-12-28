using System.Drawing;
using System.Windows.Forms;

namespace SaveLife.Tests;

public sealed class IconResourceTests
{
    [Fact]
    public void TrayIcon_IsEmbeddedAndLoadable()
    {
        using var stream = typeof(SaveLife.App).Assembly.GetManifestResourceStream("SaveLife.Assets.app.ico");

        Assert.NotNull(stream);

        using var icon = new Icon(stream!, SystemInformation.SmallIconSize);
        Assert.Equal(SystemInformation.SmallIconSize, icon.Size);
    }
}
