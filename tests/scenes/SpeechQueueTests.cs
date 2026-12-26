using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>The speech catalogue and queue rules; subtitles go to a fake mission.</summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class SpeechQueueTests
{
    /// <summary>Frees the mission.</summary>
    [GdUnit4.AfterTest]
    public void After() => Cleanup();

    /// <summary>Real catalogue lookups work and unknown ids return null.</summary>
    [GdUnit4.TestCase]
    public void CatalogLookup()
    {
        var cue = EnglishSpeechCatalog.Get("m01.intro");
        Assert.That(cue, Is.Not.Null);
        Assert.That(cue!.Classification, Is.EqualTo("speech"));
        Assert.That(EnglishSpeechCatalog.Get("no.such.cue"), Is.Null);
        Assert.That(EnglishSpeechCatalog.Find(cue.Text), Is.SameAs(cue));
    }

    /// <summary>A queue on a fake mission in the tree.</summary>
    private static (SpeechMission, MissionSpeechQueue) Make()
    {
        var mission = Add(new SpeechMission());
        var queue = new MissionSpeechQueue { Mission = mission };
        mission.AddChild(queue);
        return (mission, queue);
    }

    /// <summary>A cue queues once, can be forgotten and queued again, and unknown ids are ignored.</summary>
    [GdUnit4.TestCase]
    public void QueueDedupes()
    {
        var (_, queue) = Make();
        queue.Enqueue("m01.intro");
        queue.Enqueue("m01.intro");
        queue.Enqueue("no.such.cue");
        Assert.That(queue.PendingCount, Is.EqualTo(1));
        queue.Forget("m01.intro");
        queue.Enqueue("m01.intro");
        Assert.That(queue.PendingCount, Is.EqualTo(2));
        queue.Cancel();
        Assert.That((queue.PendingCount, queue.Busy), Is.EqualTo((0, false)));
    }

    /// <summary>The next cue starts on process and shows a subtitle; a suspended mission holds the queue.</summary>
    [GdUnit4.TestCase]
    public void QueueStartsAndSuspends()
    {
        var (mission, queue) = Make();
        mission.Suspended = true;
        queue.Enqueue("m01.intro");
        queue._Process(0.1);
        Assert.That(queue.PendingCount, Is.EqualTo(1));
        mission.Suspended = false;
        queue._Process(0.1);
        Assert.That((queue.PendingCount, queue.CurrentCueId), Is.EqualTo((0, "m01.intro")));
        Assert.That(mission.Shown, Is.Not.Empty);
        queue.Cancel();
    }
}
