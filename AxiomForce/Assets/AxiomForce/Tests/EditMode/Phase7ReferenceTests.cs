using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using Object = UnityEngine.Object;

namespace AxiomForce.Tests
{
    /// <summary>Compares the shipped action metadata and the subtitle cue map against native reference captures.</summary>
    public sealed class Phase7ReferenceTests
    {
        private JsonDocument _reference = null!;

        /// <summary>Loads the native fixture outside Resources so it never enters the game build.</summary>
        [OneTimeSetUp]
        public void ReadNativeCapture()
        {
            string file = ProjectFiles.Fixture("input_and_locale.json.gz");
            using var compressed = new GZipStream(File.OpenRead(file), CompressionMode.Decompress);
            _reference = JsonDocument.Parse(compressed);
        }

        /// <summary>Closes the native fixture after every comparison in this class has run.</summary>
        [OneTimeTearDown]
        public void CloseNativeCapture() => _reference.Dispose();

        /// <summary>Validates every native binding and its corresponding path in the existing project-wide Unity asset.</summary>
        [Test]
        public void EffectiveActionCatalogMatchesReference()
        {
            var captured = _reference.RootElement.GetProperty("actions");
            var catalog = AxInputCatalog.Defaults;
            var asset = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/Settings/InputSystem_Actions.inputactions");
            Assert.That(AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(asset)), Is.EqualTo("2bcd2660ca9b64942af0de543d8d7100"));
            Assert.That(InputSystem.actions, Is.SameAs(asset), "project-wide asset reference");
            Assert.That(catalog.Keys, Is.EquivalentTo(captured.EnumerateObject().Select(row => row.Name)));
            Assert.That(asset.actionMaps.Single().actions.Select(action => action.name), Is.EquivalentTo(catalog.Keys));
            foreach (var row in captured.EnumerateObject())
            {
                var actual = catalog[row.Name];
                Assert.That(actual.Deadzone, Is.EqualTo(row.Value.GetProperty("deadzone").GetSingle()), row.Name);
                var referenceBindings = row.Value.GetProperty("bindings");
                Assert.That(actual.Bindings.Length, Is.EqualTo(referenceBindings.GetArrayLength()), row.Name);
                var inputs = asset.FindAction(row.Name).bindings.Where(binding => !binding.isComposite && binding.name != "modifier").ToArray();
                Assert.That(inputs.Select(binding => binding.path), Is.EqualTo(actual.Bindings.Select(binding => binding.Control)), row.Name);
                for (int i = 0; i < actual.Bindings.Length; i++)
                    CompareBinding(actual.Bindings[i], referenceBindings[i], row.Name + "/" + i);
            }
        }

        /// <summary>Checks key types, device IDs, axis signs and every chord bit individually.</summary>
        private static void CompareBinding(AxInputBinding actual, JsonElement native, string label)
        {
            string String(string key) => native.TryGetProperty(key, out var value) ? value.GetString()! : "";
            int Number(string key) => native.TryGetProperty(key, out var value) ? value.GetInt32() : 0;
            bool Flag(string key) => native.TryGetProperty(key, out var value) && value.GetBoolean();
            float direction = native.TryGetProperty("direction", out var axis) ? axis.GetSingle() : 0;
            Assert.That((actual.Kind, actual.Device, actual.Physical, actual.Keycode, actual.Name, actual.Code,
                    actual.Direction, actual.Shift, actual.Ctrl, actual.Alt, actual.Meta, actual.CommandOrControl, actual.Location),
                Is.EqualTo((String("kind"), Number("device"), Number("physical"), Number("keycode"), String("name"),
                    Number("code"), direction, Flag("shift"), Flag("ctrl"), Flag("alt"),
                    Flag("meta"), Flag("command_or_control"), Number("location"))), label);
        }

        /// <summary>Verifies every stable cue ID maps to the same authored key, even when two cues display the same string.</summary>
        [Test]
        public void SubtitleKeyMapMatchesReference()
        {
            using var actual = JsonDocument.Parse(AssetPaths.LoadText("app://assets/translations/subtitle_bindings.json")!);
            var native = _reference.RootElement.GetProperty("cue_bindings");
            Assert.That(actual.RootElement.EnumerateObject().Select(row => row.Name),
                Is.EquivalentTo(native.EnumerateObject().Select(row => row.Name)));
            foreach (var row in native.EnumerateObject())
                Assert.That(actual.RootElement.GetProperty(row.Name).GetString(), Is.EqualTo(row.Value.GetString()), row.Name);
        }
    }
}
