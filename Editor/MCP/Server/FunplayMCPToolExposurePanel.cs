// Copyright (C) Funplay. Licensed under MIT.

using System;
using Funplay.Editor.Settings;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Funplay.Editor.MCP.Server
{
    // Keep the two choices in the panel. Opening a native popup can crash the
    // Editor before a managed change callback (including when opened via Space).
    internal sealed class ToolProfileSelector : VisualElement
    {
        private readonly Button toggle;
        private readonly VisualElement choices = new VisualElement();
        private readonly Action<string> changed;
        private string current;

        internal ToolProfileSelector(string label, string profile, Action<string> changed)
        {
            this.changed = changed;
            var row = new VisualElement();
            row.style.flexDirection = choices.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.Add(new Label(label));
            toggle = ActionButton("profile-toggle", "", () => SetOpen(!IsOpen));
            row.Add(toggle);
            Add(row);
            choices.Add(ActionButton("profile-core", "Core", () => Select("core")));
            choices.Add(ActionButton("profile-full", "Full", () => Select("full")));
            choices.Add(ActionButton("profile-cancel", "Cancel", () => SetOpen(false)));
            Add(choices);
            RegisterCallback<KeyDownEvent>(evt =>
            {
                if (!IsOpen || evt.keyCode != KeyCode.Escape) return;
                SetOpen(false);
                evt.StopPropagation();
            });
            SetValueWithoutNotify(profile);
            SetOpen(false);
        }

        private static Button ActionButton(string name, string caption, Action activate)
        {
            var button = new Button(activate) { name = name, text = caption, focusable = true };
            button.style.flexGrow = 1;
            // Editor panels do not consistently translate Space into NavigationSubmit.
            button.RegisterCallback<KeyDownEvent>(evt =>
            {
                if (evt.keyCode != KeyCode.Space) return;
                evt.StopImmediatePropagation();
#if !UNITY_6000_0_OR_NEWER
                evt.PreventDefault();
#endif
                activate();
            }, TrickleDown.TrickleDown);
            return button;
        }

        internal bool IsOpen => choices.style.display.value == DisplayStyle.Flex;

        private void SetOpen(bool open)
        {
            choices.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            toggle.text = current + (open ? " ▴" : " ▾");
            if (panel != null) (open ? choices.Q<Button>("profile-" + current) : toggle).Focus();
        }

        internal void SetValueWithoutNotify(string profile)
        {
            current = MCPToolExportPolicy.ToSettingValue(MCPToolExportPolicy.Parse(profile));
            toggle.text = current + (IsOpen ? " ▴" : " ▾");
        }

        internal void Select(string profile)
        {
            var previous = current;
            SetValueWithoutNotify(profile);
            SetOpen(false);
            if (previous != current) changed(current);
        }
    }

    internal sealed class FunplayMCPToolExposurePanel
    {
        private readonly ISettingsController _settings;
        private readonly Action _refreshStatus;

        public FunplayMCPToolExposurePanel(ISettingsController settings, Action refreshStatus)
        {
            _settings = settings;
            _refreshStatus = refreshStatus;
        }

        public void AddTo(VisualElement parent)
        {
            var toolProfileField = new ToolProfileSelector("Tool Exposure", _settings.MCPToolExportProfile, profile =>
            {
                _settings.MCPToolExportProfile = profile;
                _refreshStatus?.Invoke();
            });
            toolProfileField.style.flexGrow = 1;
            toolProfileField.style.flexShrink = 1;
            toolProfileField.style.minWidth = 0;
            toolProfileField.style.marginBottom = 0;

            // Gear button opening the full Tool Exposure settings window (per-tool checklist),
            // so the row's core/full quick-switch also offers one-click access to fine-grained control.
            // Pre-select the currently-active profile as the list to edit (read fresh on click), so
            // switching to "full" and opening the settings edits the full list, not core.
            var settingsButton = new Button(() => FunplayToolExposureWindow.ShowWindow(_settings.MCPToolExportProfile))
            {
                tooltip = "Open the Tool Exposure settings window"
            };
            var gearIcon = EditorGUIUtility.IconContent(EditorGUIUtility.isProSkin ? "d_SettingsIcon" : "SettingsIcon");
            if (gearIcon != null && gearIcon.image != null)
            {
                settingsButton.style.backgroundImage = new StyleBackground((Texture2D)gearIcon.image);
            }
            else
            {
                // Fallback if the built-in icon can't be resolved on this editor version/skin.
                settingsButton.text = "\u2699";
            }
            settingsButton.style.width = 22;
            settingsButton.style.minWidth = 22;
            settingsButton.style.maxWidth = 22;
            settingsButton.style.height = 20;
            settingsButton.style.flexShrink = 0;
            settingsButton.style.marginLeft = 4;
            settingsButton.style.marginTop = 0;
            settingsButton.style.marginBottom = 0;

            // Keep the gear next to the profile selector.
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.marginBottom = 4;
            row.Add(toolProfileField);
            row.Add(settingsButton);
            parent.Add(row);

            var hint = new Label("core reduces tool-list noise for AI clients. full exposes every tool.");
            hint.style.fontSize = 10;
            hint.style.color = new Color(0.65f, 0.65f, 0.65f);
            hint.style.marginBottom = 10;
            parent.Add(hint);
        }
    }
}
