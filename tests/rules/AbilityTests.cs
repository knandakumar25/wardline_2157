using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using Wardline;
namespace AxiomForce.Tests;


[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class AbilityTests
{
    private class TestAbility
    {
        public string Name { get; set; } = "Cyber Leap";
        public float Cooldown { get; set; } = 2.0f;
        public float Damage { get; set; } = 35.0f;
        private float _timer = 0f;

        public bool IsReady => _timer <= 0f;
        public float CooldownProgress => _timer <= 0f ? 1.0f : 1.0f - (_timer / Cooldown);

        public bool Trigger()
        {
            if (!IsReady) return false;
            _timer = Cooldown;
            return true;
        }

        public void ProcessTick(float delta)
        {
            if (_timer > 0f)
            {
                _timer = MathF.Max(0f, _timer - delta);
            }
        }
    }

    private TestAbility _ability = null!;

    [GdUnit4.BeforeTest]
    public void SetUp()
    {
        _ability = new TestAbility();
    }

    [GdUnit4.TestCase]
    public void TestInitialState_IsReady()
    {
        Assert.That(_ability.IsReady, Is.True);
        Assert.That(_ability.CooldownProgress, Is.EqualTo(1.0f));
    }

    [GdUnit4.TestCase]
    public void TestTrigger_StartsCooldown()
    {
        bool success = _ability.Trigger();
        Assert.That(success, Is.True);
        Assert.That(_ability.IsReady, Is.False);
        Assert.That(_ability.CooldownProgress, Is.EqualTo(0.0f));

        // Subsequent trigger while on cooldown should fail
        bool secondAttempt = _ability.Trigger();
        Assert.That(secondAttempt, Is.False);
    }

    [GdUnit4.TestCase]
    public void TestCooldownProgression()
    {
        _ability.Trigger();
        _ability.ProcessTick(1.0f); // 1s out of 2s elapsed -> 50%

        Assert.That(_ability.IsReady, Is.False);
        Assert.That(_ability.CooldownProgress, Is.EqualTo(0.5f).Within(0.001f));

        _ability.ProcessTick(1.0f); // remaining 1s elapsed -> ready
        Assert.That(_ability.IsReady, Is.True);
        Assert.That(_ability.CooldownProgress, Is.EqualTo(1.0f));
    }
}
