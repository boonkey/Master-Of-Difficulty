using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace MoDQaDriver;

/// Runs scenario steps in order and rewrites results.json after each one. Stops at the first failed step.
public class Runner : MonoBehaviour
{
    private const float DefaultTimeout = 30;

    private readonly JArray _steps = new();
    private readonly JArray _errors = new();
    private string _scenarioPath = "";
    private string _output = "";
    private string _runId = "";
    private string _status = "running";
    private string? _failure;
    private string _detail = "";

    public void Begin(string scenarioPath, string output, string runId)
    {
        _scenarioPath = scenarioPath;
        _output = output;
        _runId = runId;
        Application.logMessageReceived += OnLog;
        StartCoroutine(Run());
    }

    /// Every frame, because the game switches this off again whenever a scene loads. Without it the game pauses when unfocused.
    private void Update() => Application.runInBackground = true;

    private void OnLog(string message, string stackTrace, LogType type)
    {
        if (type is LogType.Error or LogType.Exception or LogType.Assert)
        {
            _errors.Add(new JObject { ["type"] = type.ToString(), ["message"] = message, ["stack"] = stackTrace });
        }
    }

    private IEnumerator Run()
    {
        Write();
        JArray? steps = null;
        try
        {
            steps = (JArray)JObject.Parse(File.ReadAllText(_scenarioPath))["steps"]!;
        }
        catch (Exception e)
        {
            _failure = "Cannot read scenario: " + e.Message;
        }
        foreach (var step in (steps ?? new JArray()).Cast<JObject>())
        {
            _detail = "";
            var started = Time.realtimeSinceStartup;
            // Nested waits are unrolled here so that a failure inside any of them is caught.
            var work = new Stack<IEnumerator>();
            work.Push(Execute(step));
            while (work.Count > 0)
            {
                object? wait = null;
                try
                {
                    if (!work.Peek().MoveNext())
                    {
                        work.Pop();
                        continue;
                    }
                    wait = work.Peek().Current;
                }
                catch (Exception e)
                {
                    _failure = e is StepFailed ? e.Message : e.ToString();
                    break;
                }
                if (wait is IEnumerator nested and not CustomYieldInstruction)
                {
                    work.Push(nested);
                }
                else
                {
                    yield return wait;
                }
            }
            _steps.Add(new JObject
            {
                ["step"] = step,
                ["ok"] = _failure == null,
                ["detail"] = _failure ?? _detail,
                ["seconds"] = Math.Round(Time.realtimeSinceStartup - started, 2)
            });
            Write();
            if (_failure != null)
            {
                File.WriteAllText(Path.Combine(_output, "failure-ui.txt"), Ui.Dump());
                yield return new WaitForEndOfFrame();
                Shot("failure");
                break;
            }
        }
        _status = _failure == null ? "finished" : "failed";
        Write();
        Application.Quit();
    }

    private IEnumerator Execute(JObject step)
    {
        var timeout = (float?)step["timeout"] ?? DefaultTimeout;
        var target = step["target"] as JObject ?? new JObject();
        switch ((string?)step["do"])
        {
            case "window":
                Screen.SetResolution((int)step["width"]!, (int)step["height"]!, FullScreenMode.Windowed);
                yield return new WaitForSecondsRealtime(1);
                GiveFocusBack();
                yield return new WaitForSecondsRealtime(1);
                _detail = $"{Screen.width}x{Screen.height} {Screen.fullScreenMode}, focused: {Application.isFocused}";
                break;
            case "wait":
                yield return WaitFor(target, timeout, _ => null);
                break;
            case "click":
                yield return WaitFor(target, timeout, Ui.Blocker);
                Ui.Click(Pick(target)!);
                yield return null;
                yield return null;
                break;
            case "setText":
                yield return WaitFor(target, timeout, e => e is TextField ? null : "it is not a text field");
                var field = (TextField)Pick(target)!;
                field.value = ((string)step["value"]!).Replace("{run}", _runId);
                _detail = "now \"" + field.value + "\"";
                yield return null;
                break;
            case "absent":
                yield return new WaitForSecondsRealtime(0.5f);
                var found = Ui.FindVisible(target);
                if (found.Count > 0)
                {
                    throw new StepFailed("Should not be visible: " + Ui.Describe(found[0]));
                }
                break;
            case "shot":
                yield return new WaitForSecondsRealtime((float?)step["delay"] ?? 0.5f);
                yield return new WaitForEndOfFrame();
                Shot((string)step["file"]!);
                break;
            case "dump":
                File.WriteAllText(Path.Combine(_output, (string)step["file"]! + ".txt"), Ui.Dump());
                break;
            case "saveGame":
                using (var stream = File.Create(Path.Combine(_output, (string)step["file"]! + ".timber")))
                {
                    Hooks().Save(stream);
                }
                break;
            case "openOptions":
                Hooks().OptionsBox.Show();
                yield return null;
                break;
            default:
                throw new StepFailed("Unknown step: " + step["do"]);
        }
    }

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr window);

    /// Windows only lets the front program hand over focus, and at this point that is the game.
    private static void GiveFocusBack()
    {
        if (long.TryParse(ModStarter.Argument("-modQaFocus"), out var window) && window != 0)
        {
            SetForegroundWindow(new IntPtr(window));
        }
    }

    private static GameHooks Hooks() => GameHooks.Current ?? throw new StepFailed("No game is loaded.");

    private static VisualElement? Pick(JObject target) =>
        Ui.FindVisible(target).Skip((int?)target["index"] ?? 0).FirstOrDefault();

    /// Waits until the target is there, passes the check, and has stopped moving.
    private IEnumerator WaitFor(JObject target, float timeout, Func<VisualElement, string?> check)
    {
        var deadline = Time.realtimeSinceStartup + timeout;
        var reason = "not found on screen";
        VisualElement? last = null;
        var lastBounds = default(Rect);
        while (Time.realtimeSinceStartup < deadline)
        {
            var element = Pick(target);
            if (element != null)
            {
                var problem = check(element);
                if (problem == null && element == last && element.worldBound == lastBounds)
                {
                    _detail = Ui.Describe(element);
                    yield break;
                }
                reason = problem ?? "it keeps moving";
                last = element;
                lastBounds = element.worldBound;
            }
            yield return new WaitForSecondsRealtime(0.1f);
        }
        throw new StepFailed($"Gave up after {timeout:0}s on {target.ToString(Formatting.None)}: {reason}");
    }

    private void Shot(string file)
    {
        var texture = ScreenCapture.CaptureScreenshotAsTexture();
        File.WriteAllBytes(Path.Combine(_output, file + ".png"), texture.EncodeToPNG());
        _detail = $"{texture.width}x{texture.height}";
        Destroy(texture);
    }

    private void Write()
    {
        var result = new JObject
        {
            ["run"] = _runId,
            ["status"] = _status,
            ["failure"] = _failure,
            ["steps"] = _steps,
            ["errors"] = _errors
        };
        var path = Path.Combine(_output, "results.json");
        File.WriteAllText(path + ".tmp", result.ToString());
        File.Copy(path + ".tmp", path, true);
        File.Delete(path + ".tmp");
    }

    private class StepFailed : Exception
    {
        public StepFailed(string message) : base(message)
        {
        }
    }
}
