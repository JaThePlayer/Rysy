using Hexa.NET.ImGui;
using Rysy.Graphics;
using Rysy.Gui;
using Rysy.Gui.Windows;
using Rysy.Helpers;
using Rysy.Signals;

namespace Rysy.Components;

internal sealed class MapTabs : IMenubarIndicator, ISignalListener<MapSwapped> {
    public MapTabs() {
        _recentMapDropdown = new MenubarDropdownEntry<Persistence.RecentMap>("", "rysy.menubar.file.openRecent", 
            () => Persistence.Instance.RecentMaps,
            tToString: p => new Searchable(Persistence.Instance.RecentMaps.Count(p2 => p2.Name == p.Name) > 1
                    ? $"{p.Name} [{p.Filename.Censor().CorrectSlashes()}]"
                    : p.Name),
            run: p => CreateNewTabWithNewMap(EditorState.Current!, p.Filename),
            disabled: () => EditorState.Current is not {},
            addToCommandPalette: false,
            icon: ImGuiIcons.FolderOpen
        );

        _loadFromFileButton = new MenubarButtonEntry("", "rysy.menubar.file.openMap", 
            () => {
                if (FileDialogHelper.TryOpen("bin", out var path)) {
                    CreateNewTabWithNewMap(EditorState.Current!, path);
                }
            },
            disabled: () => EditorState.Current is not {},
            addToCommandPalette: false,
            icon: ImGuiIcons.FolderOpen
        );
    }

    private readonly DragDropCtx<MapTab> _dragDropCtx = new("tabs");

    private readonly IMenubarEntry _recentMapDropdown;
    private readonly IMenubarEntry _loadFromFileButton;

    private readonly List<MapTab> _tabs = [];

    private int _currentTabIdx = 0;

    public void OnSignal(MapSwapped signal) {
        if (_tabs.Count == 0) {
            return;
        }

        if (_tabs.Any(t => t.Map == signal.NewMap))
            return;

        if (signal.NewMap is null) {
        } else {
            _tabs[_currentTabIdx] = CreateTabFromCurrentState(signal.State, signal.NewMap);
        }
    }

    private MapTab CreateTabFromCurrentState(EditorState state, Map map) {
        return new MapTab(map, state.CurrentRoom, state.Camera.Clone());
    }

    public void RenderMenubarIndicator(Menubar menubar) {
        if (EditorState.Current is not { } currentState)
            return;

        var i = 0;
        if (_tabs.Count == 0 && currentState.Map is {}) {
            _tabs.Add(CreateTabFromCurrentState(currentState, currentState.Map));
        }

        foreach (var tab in _tabs)
        {
            using var __ = ScopedImGui.Id(i);

            if (currentState.Map == tab.Map)
                _currentTabIdx = i;
            
            var mapName = tab.Map.GetDisplayName();
            if (ImGui.Selectable(mapName, _currentTabIdx == i, new NumVector2(ImGui.CalcTextSize(mapName).X, 0f)) && _currentTabIdx != i) {
                RysyState.RegisterOnEndOfThisFrame((this, currentState, tab), static s => s.Item1.ChangeToTab(s.currentState, s.tab));
            }

            if (_dragDropCtx.DragDrop(tab) is { } droppedTab) {
                var droppedIdx = _tabs.IndexOf(droppedTab);
                RysyState.RegisterOnEndOfThisFrame((_tabs, i, droppedIdx, droppedTab, tab),
                    static s => (s._tabs[s.i], s._tabs[s.droppedIdx]) = (s.droppedTab, s.tab));
            }

            var sid = ImGuiManager.Interpolator.Utf8($"tab_ctx_{i}");
            ImGui.OpenPopupOnItemClick(sid, ImGuiPopupFlags.MouseButtonRight);

            if (ImGui.BeginPopupContextWindow(sid, ImGuiPopupFlags.NoOpenOverExistingPopup | ImGuiPopupFlags.MouseButtonRight)) {
                using (_ = ScopedImGui.Disabled(_tabs.Count == 1))
                if (ImGuiManager.TranslatedButton("rysy.tabs.remove")) {
                    RysyState.RegisterOnEndOfThisFrame((this, currentState, tab), static s => s.Item1.RemoveTab(s.currentState, s.tab));
                    ImGui.CloseCurrentPopup();
                }

                ImGui.EndPopup();
            }

            ImGui.SameLine();
            i++;
        }

        if (ImGui.BeginMenu("+"u8).WithTranslatedTooltip("rysy.tabs.createNew.tooltip")) {
            _recentMapDropdown.RenderGui(menubar);
            _loadFromFileButton.RenderGui(menubar);

            ImGui.EndMenu();
        }
    }

    private void CreateNewTabWithNewMap(EditorState currentState, string path) {
        if (_tabs.FirstOrDefault(t => t.Map.Filepath == path) is {} existingTab) {
            ChangeToTab(currentState, existingTab);
            return;
        }

        var mapBin = BinaryPacker.FromBinary(path);
        var map = Map.FromBinaryPackage(mapBin);

        _currentTabIdx = _tabs.Count - 1;
        var tab = new MapTab(map, null, null);
        _tabs.Add(tab);
        RysyState.RegisterOnEndOfThisFrame((this, currentState, tab), static s => s.Item1.ChangeToTab(s.currentState, s.tab));
    }

    private void ChangeToTab(EditorState editorState, MapTab newTab) {
        var currentTab = _tabs.FirstOrDefault(t => t.Map == editorState.Map);
        if (currentTab is not null) {
            if (currentTab.Map == newTab.Map)
                return;

            _tabs[_tabs.IndexOf(currentTab)] = CreateTabFromCurrentState(editorState, editorState.Map!);
        }

        editorState.Map = newTab.Map;

        if (newTab.CurrentRoom is not null)
            editorState.CurrentRoom = newTab.CurrentRoom;
        if (newTab.Camera is not null) {
            editorState.Camera.Scale = newTab.Camera.Scale;
            editorState.Camera.Goto(newTab.Camera.Pos);
        }
    }

    private void RemoveTab(EditorState editorState, MapTab toRemove) {
        var currentTab = _tabs.FirstOrDefault(t => t.Map == editorState.Map);
        if (currentTab == toRemove) {
            if (_tabs.FirstOrDefault(t => t != currentTab) is {} otherTab)
                ChangeToTab(editorState, otherTab);
        }

        _tabs.RemoveAll(t => t.Map == toRemove.Map);
    }

    record MapTab(Map Map, Room? CurrentRoom, Camera? Camera);
}
