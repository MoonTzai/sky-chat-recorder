using System.Text.Json;
using Xunit;
using SkyChatRecorder.Core.Models;
using SkyChatRecorder.Core.Services;

namespace SkyChatRecorder.Tests;

public class ClipboardShiftAttributionTests
{
    private static readonly IntPtr Game = new(101);
    private static readonly IntPtr OtherWindow = new(102);

    [Fact]
    public void DirectShiftPressMarksOtherAndUnmodifiedEventStaysUnknown()
    {
        var tracker=new ClipboardShiftAttribution();
        Assert.Equal(SpeakerRole.Unknown,tracker.Classify(Game,"s",100,false));
        Assert.Equal(SpeakerRole.Other,tracker.Classify(Game,"s",120,true));
        Assert.Equal(SpeakerRole.Other,tracker.Classify(Game,"s",140,true));
        Assert.Equal(SpeakerRole.Unknown,tracker.Classify(Game,"s",300,false));
    }

    [Fact]
    public void DelayedClipboardWithinGraceAfterReleaseIsAttributedOnlyOnce()
    {
        var tracker=new ClipboardShiftAttribution();
        tracker.Sample(Game,"s",1000,true);
        tracker.Sample(Game,"s",1020,false);
        Assert.Equal(SpeakerRole.Other,tracker.Classify(Game,"s",1140,false));
        Assert.Equal(SpeakerRole.Unknown,tracker.Classify(Game,"s",1141,false));
    }

    [Fact]
    public void ReleaseGraceHasAnExactFiniteBoundary()
    {
        var tracker=new ClipboardShiftAttribution();
        tracker.Sample(Game,"s",1000,true);
        Assert.Equal(SpeakerRole.Other,tracker.Classify(Game,"s",1000+ClipboardShiftAttribution.ReleaseGraceMilliseconds,false));
        tracker.Sample(Game,"s",2000,true);
        Assert.Equal(SpeakerRole.Unknown,tracker.Classify(Game,"s",2001+ClipboardShiftAttribution.ReleaseGraceMilliseconds,false));
    }

    [Fact]
    public void ContextChangesAndPauseCannotCarryShiftAttribution()
    {
        var tracker=new ClipboardShiftAttribution();
        tracker.Sample(Game,"s",1000,true);
        Assert.Equal(SpeakerRole.Unknown,tracker.Classify(OtherWindow,"s",1020,false));
        Assert.Equal(SpeakerRole.Unknown,tracker.Classify(Game,"s",1040,false));
        tracker.Sample(Game,"s",1050,true);
        Assert.Equal(SpeakerRole.Unknown,tracker.Classify(Game,"new",1060,false));
        tracker.Sample(Game,"new",1070,true);
        tracker.Reset();
        Assert.Equal(SpeakerRole.Unknown,tracker.Classify(Game,"new",1080,false));
        tracker.Sample(Game,"new",1090,true);
        tracker.Sample(IntPtr.Zero,null,1100,false);
        Assert.Equal(SpeakerRole.Unknown,tracker.Classify(Game,"new",1110,false));
    }

    [Theory]
    [InlineData(true, "Sky", true)]
    [InlineData(true, "SCRCPY", true)]
    [InlineData(true, "notepad", false)]
    [InlineData(true, null, false)]
    [InlineData(false, "Sky", true)]
    [InlineData(false, "notepad", true)]
    [InlineData(false, null, true)]
    public void SharedForegroundPolicyOnlyRestrictsWhenEnabled(bool restricted,string? processName,bool expected)
    {
        var settings=new ClipboardConfig{RestrictToForegroundProcesses=restricted,AllowedProcessNames=new(){"Sky.exe","scrcpy"}};
        int lookups=0;
        bool allowed=ClipboardService.AllowsForeground(settings,()=>{lookups++;return processName;});
        Assert.Equal(expected,allowed);
        Assert.Equal(restricted?1:0,lookups);
    }

    [Fact]
    public void SharedForegroundPolicyFollowsSwitchAndEmptyWhitelist()
    {
        var settings=new ClipboardConfig{RestrictToForegroundProcesses=true,AllowedProcessNames=new()};
        Assert.False(ClipboardService.AllowsForeground(settings,()=>"notepad"));
        settings.RestrictToForegroundProcesses=false;
        Assert.True(ClipboardService.AllowsForeground(settings,()=>throw new InvalidOperationException("Unrestricted mode must not inspect the process.")));
        settings.RestrictToForegroundProcesses=true;
        Assert.False(ClipboardService.AllowsForeground(settings,()=>"notepad"));
        settings.AllowedProcessNames.Add("Notepad.EXE");
        Assert.True(ClipboardService.AllowsForeground(settings,()=>"notepad"));
    }

    [Fact]
    public void LegacyConfigGetsF7WithoutChangingExistingRegistrationOrder()
    {
        var old=JsonSerializer.Deserialize<AppConfig>("{}")!;
        Assert.Equal(new[]{"F8","F9","F10","Alt+L","F7"},old.Hotkeys.Values());
        var previous=JsonSerializer.Deserialize<AppConfig>("{\"Hotkeys\":{\"ClipboardCapture\":\"Ctrl+F8\"}}")!;
        Assert.Equal(new[]{"Ctrl+F8","F9","F10","Alt+L","F7"},previous.Hotkeys.Values());
        Assert.Equal(5,old.Hotkeys.Values().Select(HotkeyService.Parse).Distinct().Count());
        previous.Hotkeys.ToggleClipboardWatch="Ctrl+F7";
        var restored=JsonSerializer.Deserialize<AppConfig>(JsonSerializer.Serialize(previous))!;
        Assert.Equal("Ctrl+F7",restored.Hotkeys.ToggleClipboardWatch);
    }

    [Fact]
    public async Task ClipboardSpeakerIsPersistedAtomicallyAndExportedWithoutChangingOriginalText()
    {
        using var r=new TestRoot();var svc=new SessionService(r.Path);var id=await svc.NewAsync();
        const string original="ありがとう！🌸";
        var tagged=await svc.AddTextAsync(id,original,EntrySource.Clipboard,speaker:SpeakerRole.Other);
        var plain=await svc.AddTextAsync(id,"こんにちは",EntrySource.Clipboard);
        Assert.True(await svc.IsSavedAsync(id));
        var reload=new SessionService(r.Path);await reload.InitializeAsync();
        var data=await reload.SnapshotAsync(id);
        var other=Assert.Single(data.Entries,e=>e.Id==tagged);
        Assert.Equal(SpeakerRole.Other,other.Speaker);Assert.Equal(original,other.Text);Assert.Equal(original,other.OriginalText);
        Assert.Equal(SpeakerRole.Unknown,Assert.Single(data.Entries,e=>e.Id==plain).Speaker);
        Assert.Contains("[对方] "+original,SessionService.Export(data.Entries,false,true));
    }
}
