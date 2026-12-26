using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using Wardline;
namespace AxiomForce.Tests;

/// <summary>Controller identity and physical face positions are testable without native Godot objects.</summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class InputPromptFamilyTests
{
    [GdUnit4.TestCase("Xbox Wireless Controller", PromptTypes.ControllerFamily.Xbox)]
    [GdUnit4.TestCase("Microsoft X-Box 360 pad", PromptTypes.ControllerFamily.Xbox)]
    [GdUnit4.TestCase("XINPUT Controller", PromptTypes.ControllerFamily.Xbox)]
    [GdUnit4.TestCase("Sony DualSense Wireless Controller", PromptTypes.ControllerFamily.PlayStation)]
    [GdUnit4.TestCase("DualShock 4", PromptTypes.ControllerFamily.PlayStation)]
    [GdUnit4.TestCase("PS5 Controller", PromptTypes.ControllerFamily.PlayStation)]
    [GdUnit4.TestCase("Nintendo Switch Pro Controller", PromptTypes.ControllerFamily.Nintendo)]
    [GdUnit4.TestCase("Joy-Con (L)", PromptTypes.ControllerFamily.Nintendo)]
    [GdUnit4.TestCase("Logitech F310", PromptTypes.ControllerFamily.Unknown)]
    [GdUnit4.TestCase("Generic USB Joystick", PromptTypes.ControllerFamily.Unknown)]
    [GdUnit4.TestCase("", PromptTypes.ControllerFamily.Unknown)]
    /// <summary>Reported identities select only recognized families; generic devices stay neutral.</summary>
    public void IdentitySelectsRecognizedFamilyAndKeepsUnknownNeutral(string identity, PromptTypes.ControllerFamily expected) =>
        Assert.That(InputPromptLabels.DetectFamily(identity), Is.EqualTo(expected));

    [GdUnit4.TestCase(PromptTypes.ControllerFamily.Xbox, "A", "B", "X", "Y")]
    [GdUnit4.TestCase(PromptTypes.ControllerFamily.PlayStation, "Cross", "Circle", "Square", "Triangle")]
    [GdUnit4.TestCase(PromptTypes.ControllerFamily.Nintendo, "B", "A", "Y", "X")]
    [GdUnit4.TestCase(PromptTypes.ControllerFamily.Unknown, "South face", "East face", "West face", "North face")]
    /// <summary>Family naming changes never move the four physical face-button functions.</summary>
    public void LabelsFollowPhysicalPositionsAcrossFamilies(PromptTypes.ControllerFamily family, string south, string east, string west, string north)
    {
        string[] expected = { south, east, west, north };
        for (int position = 0; position < expected.Length; position++)
            Assert.That(InputPromptLabels.ButtonLabel(position, family), Is.EqualTo(expected[position]));
    }
}
