#nullable enable
using System;
using System.Collections;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace AxiomForce
{
    /// <summary>Shows threaded scene progress and returns unavailable destinations to the menu.</summary>
    internal sealed class FrontEndLoading : MonoBehaviour
    {
        private const string Content = "CenterContainer/MainPanel/VBoxContainer/";
        private const string Boot = "Assets/AxiomForce/Scenes/Boot.unity";
        private FrontEndScreen _screen = null!;
        private Graphic? _fade;
        private Slider? _progress;
        private TMP_Text? _status;
        private int _percent;
        private AsyncOperation? _backgroundLoad;

        /// <summary>True while Unity owns an activation-controlled scene load.</summary>
        internal bool HasPendingScene => _backgroundLoad != null;

        /// <summary>Starts a single load owned by this screen.</summary>
        internal static void Bind(FrontEndScreen screen, string target)
        {
            var loader = screen.gameObject.AddComponent<FrontEndLoading>();
            loader._screen = screen;
            loader._fade = screen.Node("FadeOverlay")?.GetComponent<Graphic>();
            loader._progress = screen.Node(Content + "ProgressBar")?.GetComponent<Slider>();
            loader._status = screen.Label(Content + "StatusLabel");
            if (screen.Node(Content + "SpinnerContainer") is Transform spinner)
                spinner.gameObject.AddComponent<FrontEndSpinner>().raycastTarget = false;
            if (LocaleService.Instance is { } locale) locale.LanguageChanged += loader.RefreshLogo;
            loader.RefreshLogo("");
            loader.StartCoroutine(loader.Load(target));
        }

        /// <summary>Matches an original campaign/world path with the sole corresponding enabled Unity scene.</summary>
        internal static int BuildIndex(string target)
        {
            if (string.IsNullOrEmpty(target)) return -1;
            bool sourcePath = target == WorldCatalog.Scene
                || target.StartsWith("app://scenes/ui/", StringComparison.Ordinal)
                || target.StartsWith("app://scenes/cutscenes/", StringComparison.Ordinal);
            for (int i = 1; !sourcePath && i <= LevelCatalog.Count; i++)
                sourcePath = target == LevelCatalog.ScenePath(i);
            int result = -1;
            for (int index = 0; index < SceneManager.sceneCountInBuildSettings; index++)
            {
                string path = SceneUtility.GetScenePathByBuildIndex(index);
                bool matches = string.Equals(path, target, StringComparison.Ordinal) ||
                    (sourcePath && string.Equals(Path.GetFileNameWithoutExtension(target),
                        Path.GetFileNameWithoutExtension(path), StringComparison.OrdinalIgnoreCase));
                if (!matches || !Application.CanStreamedLevelBeLoaded(index)) continue;
                if (result >= 0) return -1;
                result = index;
            }
            return result;
        }

        /// <summary>Maps the two front-end destinations used by the reference pause loading screen.</summary>
        internal static string? MenuRoute(string target) => target switch
        {
            "app://scenes/main_menu/main_menu.scene" => "main_menu",
            "app://scenes/main_menu/level_selection.scene" => "level_selection",
            "app://scenes/main_menu/character_selection.scene" => "character_selection",
            _ => null
        };

        /// <summary>Loads in the background, allowing activation after the closing fade.</summary>
        private IEnumerator Load(string target)
        {
            string? menu = MenuRoute(target);
            bool mountMenuInPlace = menu != null && SceneManager.GetActiveScene().path == Boot;
            int index = BuildIndex(menu != null ? Boot : target);
            Status("Loading scene...");
            if (_fade != null)
            {
                _fade.transform.SetAsLastSibling();
                _fade.raycastTarget = true;
            }
            if (!mountMenuInPlace && index < 0)
            {
                yield return Fade(1, 0);
                Recover();
                yield break;
            }

            var pending = _backgroundLoad = mountMenuInPlace ? null : BeginLoad(index);
            yield return Fade(1, 0);
            if (!mountMenuInPlace && pending == null) { Recover(); yield break; }
            while (pending != null && pending.progress < .9f)
            {
                SetProgress(Mathf.Clamp((int)(pending.progress * (100f / .9f)), 0, 99));
                yield return null;
            }
            SetProgress(100);
            Status("Complete!");
            yield return new WaitForSecondsRealtime(.3f);
            yield return Fade(0, 1);
            if (pending == null) { if (menu != null) _screen.Host.Show(menu); yield break; }
            _screen.Host.ReleasePause();
            pending.allowSceneActivation = true;
            yield return pending;
            _backgroundLoad = null;
            if (menu != null) _screen.Host.Show(menu);
            else _screen.Host.Arrived();
        }

        /// <summary>Begins activation-controlled loading after validation and handles editor-side scene removal.</summary>
        private static AsyncOperation? BeginLoad(int index)
        {
            try
            {
                var operation = SceneManager.LoadSceneAsync(index);
                if (operation != null) operation.allowSceneActivation = false;
                return operation;
            }
            catch (ArgumentException) { return null; }
            catch (InvalidOperationException) { return null; }
        }

        /// <summary>Applies the reference three-tenths-second fade independently of gameplay time.</summary>
        private IEnumerator Fade(float from, float to)
        {
            if (_fade == null) yield break;
            _fade.gameObject.SetActive(true);
            float time = 0;
            while (time < .3f)
            {
                _fade.color = new Color(0, 0, 0, Mathf.Lerp(from, to, time / .3f));
                yield return null;
                time += Time.unscaledDeltaTime;
            }
            _fade.color = new Color(0, 0, 0, to);
            _fade.gameObject.SetActive(to > 0);
        }

        /// <summary>Displays a selectable menu return using the loading panel's own font.</summary>
        private void Recover()
        {
            _screen.Back = () =>
            {
                if (SceneManager.GetActiveScene().path == Boot || SceneManager.GetActiveScene().buildIndex < 0)
                    _screen.Host.Show("main_menu");
                else _screen.Host.Load("app://scenes/main_menu/main_menu.scene");
            };
            Status("This destination is unavailable.");
            if (_status == null) return;
            var button = FrontEndMenuWidgets.Button(_status.transform.parent, "ReturnToMenu",
                Tr("Return to Main Menu"), () => _screen.Back?.Invoke(), 320, 52);
            _screen.Focus(button);
        }

        /// <summary>Updates the translated status while retaining numeric progress for locale changes.</summary>
        private void SetProgress(int percent)
        {
            _percent = percent;
            if (_progress != null) _progress.normalizedValue = percent * .01f;
            if (_status != null) _status.text = Tr("Loading... ") + percent + "%";
        }

        /// <summary>Updates the message without altering the active load.</summary>
        private void Status(string message) { if (_status != null) _status.text = Tr(message); }

        /// <summary>Changes the branding in place and redraws in-progress text.</summary>
        private void RefreshLogo(string _)
        {
            string key = LocaleService.Instance?.Language.Key ?? "english";
            const string logo = "app://assets/images/axiom_force_title_2d";
            var texture = key == "english" ? null : AssetPaths.Load<Texture2D>(logo + "_" + key + ".png");
            var banner = _screen.Node(Content + "TitleLogoBanner")?.GetComponent<RawImage>();
            if (banner != null && (texture ?? AssetPaths.Load<Texture2D>(logo + ".png")) is { } resolved)
                banner.texture = resolved;
            if (_percent is > 0 and < 100) SetProgress(_percent);
        }

        /// <summary>Resolves a written string through the active locale.</summary>
        private static string Tr(string text) => LocaleService.Instance?.Translate(text) ?? text;

        /// <summary>Stops localization callbacks when this screen loses ownership.</summary>
        private void OnDisable()
        {
            // Unity cannot cancel a scene load. Release activation if the owner is destroyed during shutdown.
            if (_backgroundLoad != null) _backgroundLoad.allowSceneActivation = true;
            if (LocaleService.Instance is { } locale) locale.LanguageChanged -= RefreshLogo;
        }
    }
}
