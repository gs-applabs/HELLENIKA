using System.Text.Json;
using Hellenika.Desktop.Wpf;
using Xunit;

namespace Hellenika.Tests;

public sealed class StartupPresentation15Tests
{
    [Theory]
    [InlineData(false,"never",false)]
    [InlineData(true,"always",true)]
    public void LegacySettingRetainsBehaviour(bool old,string mode,bool play)
    {
        var settings=JsonSerializer.Deserialize<StartupPresentation15>(old?"{\"IntroAtStartup\":true}":"{\"IntroAtStartup\":false}")!;
        settings.Normalize();
        Assert.Equal(mode,settings.EffectiveMode);
        Assert.Equal(play,settings.ShouldPlayAtStartup);
    }

    [Fact]
    public void OnceCompletesOnlyAfterSuccessfulPlayback()
    {
        var settings=new StartupPresentation15();
        settings.SetMode("once");
        Assert.True(settings.ShouldPlayAtStartup);
        settings.RecordCompletedPlayback(false);
        Assert.True(settings.ShouldPlayAtStartup);
        settings.RecordCompletedPlayback(true);
        Assert.False(settings.ShouldPlayAtStartup);
        settings.SetMode("once");
        Assert.False(settings.ShouldPlayAtStartup);
        settings.SetMode("never");
        settings.SetMode("once");
        Assert.True(settings.ShouldPlayAtStartup);
    }

    [Fact]
    public void AlwaysDoesNotConsumePlayback()
    {
        var settings=new StartupPresentation15();
        settings.SetMode("always");
        settings.RecordCompletedPlayback(true);
        Assert.True(settings.ShouldPlayAtStartup);
        Assert.False(settings.IntroCompleted);
    }

    [Theory]
    [InlineData(-2,0)]
    [InlineData(2,1)]
    [InlineData(double.NaN,0.65)]
    [InlineData(double.PositiveInfinity,0.65)]
    public void VolumeIsBounded(double input,double expected)
    {
        var settings=new StartupPresentation15{IntroVolume=input};
        settings.Normalize();
        Assert.Equal(expected,settings.IntroVolume);
    }

    [Fact]
    public void RoundTripPreservesOptInAndAudio()
    {
        var settings=new StartupPresentation15{IntroMuted=true,IntroVolume=0.3,IntroLanguage="english"};
        settings.SetMode("once");
        settings.RecordCompletedPlayback(true);
        var recovered=JsonSerializer.Deserialize<StartupPresentation15>(JsonSerializer.Serialize(settings))!;
        recovered.Normalize();
        Assert.Equal("once",recovered.EffectiveMode);
        Assert.False(recovered.ShouldPlayAtStartup);
        Assert.True(recovered.IntroMuted);
        Assert.Equal(0.3,recovered.IntroVolume);
        Assert.Equal("english",recovered.IntroLanguage);
    }

    [Fact]
    public void UnknownModeFailsClosed()
    {
        var settings=new StartupPresentation15{IntroMode="invalid",IntroAtStartup=true};
        settings.Normalize();
        Assert.False(settings.ShouldPlayAtStartup);
        Assert.False(settings.IntroAtStartup);
    }
}
