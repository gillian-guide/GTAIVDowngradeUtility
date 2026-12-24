using GTAIVDowngradeUtilityWPF.Services;

namespace GTAIVDowngradeUtilityWPF.Tests;

public sealed class RadioRestorationDetectorTests : IDisposable
{
    private readonly TempWorkspace _workspace = new();

    public void Dispose() => _workspace.Dispose();

    [Fact]
    public void DetectsStandardPath()
    {
        string gameDir = _workspace.CreateDirectory("game");
        _workspace.WriteFile("game/update/pc/audio/sfx/RADIO_RESTORATION.rpf", "rpf");

        Assert.True(RadioRestorationDetector.HasFusionFixRadioRestoration(gameDir));
    }

    [Fact]
    public void DetectsLowercasePathFromCaseSensitiveLinuxInstall()
    {
        string gameDir = _workspace.CreateDirectory("game");
        _workspace.WriteFile("game/update/pc/audio/sfx/radio_restoration.rpf", "rpf");

        Assert.True(RadioRestorationDetector.HasFusionFixRadioRestoration(gameDir));
    }

    [Fact]
    public void DetectsMixedCaseDirectories()
    {
        string gameDir = _workspace.CreateDirectory("game");
        _workspace.WriteFile("game/Update/PC/Audio/SFX/Radio_Restoration.RPF", "rpf");

        Assert.True(RadioRestorationDetector.HasFusionFixRadioRestoration(gameDir));
    }

    [Fact]
    public void DetectsFileDirectlyUnderPcAudioSfx()
    {
        string gameDir = _workspace.CreateDirectory("game");
        _workspace.WriteFile("game/pc/audio/sfx/RADIO_RESTORATION.rpf", "rpf");

        Assert.True(RadioRestorationDetector.HasFusionFixRadioRestoration(gameDir));
    }

    [Fact]
    public void DetectsFileNestedElsewhereUnderUpdate()
    {
        string gameDir = _workspace.CreateDirectory("game");
        _workspace.WriteFile("game/update/custom/location/RADIO_RESTORATION.rpf", "rpf");

        Assert.True(RadioRestorationDetector.HasFusionFixRadioRestoration(gameDir));
    }

    [Fact]
    public void DoesNotMatchOtherRadioArchiveNames()
    {
        string gameDir = _workspace.CreateDirectory("game");
        _workspace.WriteFile("game/update/pc/audio/sfx/radio_ny_classics.rpf", "rpf");
        _workspace.WriteFile("game/pc/audio/sfx/radio_vladivostok.rpf", "rpf");

        Assert.False(RadioRestorationDetector.HasFusionFixRadioRestoration(gameDir));
    }

    [Fact]
    public void ReturnsFalseForMissingOrEmptyDirectory()
    {
        Assert.False(RadioRestorationDetector.HasFusionFixRadioRestoration(Path.Combine(_workspace.Root, "missing")));
        Assert.False(RadioRestorationDetector.HasFusionFixRadioRestoration(string.Empty));
        string gameDir = _workspace.CreateDirectory("empty");
        Assert.False(RadioRestorationDetector.HasFusionFixRadioRestoration(gameDir));
    }
}
