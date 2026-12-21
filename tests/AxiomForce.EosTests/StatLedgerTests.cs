using AxiomForce.Eos;

namespace AxiomForce.EosTests;

/// <summary>Proves <see cref="StatLedger"/> sends only the increase of a stat, and survives bad saved data.</summary>
[TestFixture]
public class StatLedgerTests
{
    /// <summary>The first send is the whole total; later sends are only the increase.</summary>
    [Test]
    public void SendsOnlyTheIncrease()
    {
        var ledger = new StatLedger();
        Assert.That(ledger.Delta("parries_landed", 10), Is.EqualTo(10));
        ledger.Confirm("parries_landed", 10);
        Assert.That(ledger.Delta("parries_landed", 10), Is.Zero);
        Assert.That(ledger.Delta("parries_landed", 15), Is.EqualTo(5));
    }

    /// <summary>An unconfirmed send is repeated in full, so a failed send loses nothing.</summary>
    [Test]
    public void UnconfirmedAmountIsSentAgain()
    {
        var ledger = new StatLedger();
        Assert.That(ledger.Delta("missions_cleared", 3), Is.EqualTo(3));
        Assert.That(ledger.Delta("missions_cleared", 3), Is.EqualTo(3));
    }

    /// <summary>A total that goes down (a reset save) never sends a negative amount or lowers the record.</summary>
    [Test]
    public void LowerTotalsSendNothing()
    {
        var ledger = new StatLedger();
        ledger.Confirm("bosses_defeated", 5);
        Assert.That(ledger.Delta("bosses_defeated", 2), Is.Zero);
        ledger.Confirm("bosses_defeated", 2);
        Assert.That(ledger.Delta("bosses_defeated", 6), Is.EqualTo(1));
    }

    /// <summary>The ledger round-trips through JSON and ignores damaged text.</summary>
    [Test]
    public void RoundTripAndDamagedJson()
    {
        var ledger = new StatLedger();
        ledger.Confirm("cities_unlocked", 4);
        var copy = StatLedger.FromJson(ledger.ToJson());
        Assert.That(copy.Delta("cities_unlocked", 6), Is.EqualTo(2));
        Assert.That(StatLedger.FromJson("{not json").Delta("cities_unlocked", 6), Is.EqualTo(6));
        Assert.That(StatLedger.FromJson("").Delta("x", 1), Is.EqualTo(1));
    }
}
