namespace Armoire.Features.VanillaSearch.UI;

using Armoire.Core.Localization;
using Armoire.Features.VanillaSearch.Presentation;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Textures;
using Dalamud.Plugin.Services;
using System.Linq;
using System.Numerics;

public class VanillaReplacementWindow {
    private readonly ILocalizationService loc;
    private readonly ITextureProvider textureProvider;
    private readonly IVanillaReplacementPresenter presenter;

    public VanillaReplacementWindow(
        ILocalizationService loc,
        ITextureProvider textureProvider,
        IVanillaReplacementPresenter presenter) {
        this.loc = loc;
        this.textureProvider = textureProvider;
        this.presenter = presenter;
    }

    public void Draw() {
        if (!this.presenter.IsVisible) {
            return;
        }

        bool windowOpen = this.presenter.IsVisible;
        ImGui.SetNextWindowSize(new Vector2(650, 550), ImGuiCond.FirstUseEver);

        if (ImGui.Begin(this.loc.GetString("UI_VanillaWindow_Title"), ref windowOpen, ImGuiWindowFlags.NoCollapse)) {
            if (!windowOpen) {
                this.presenter.IsVisible = false;
            }

            // Local variables for ImGui ref inputs
            string searchName = this.presenter.SearchName;
            string searchExpansion = this.presenter.SearchExpansion;
            string searchOrigin = this.presenter.SearchOrigin;

            ImGui.SetNextItemWidth(ImGui.GetContentRegionAvail().X);
            if (ImGui.InputTextWithHint("##SearchName", this.loc.GetString("UI_VanillaWindow_SearchName"), ref searchName, 128)) {
                this.presenter.SearchName = searchName;
            }

            float halfWidth = (ImGui.GetContentRegionAvail().X - ImGui.GetStyle().ItemSpacing.X) / 2f;

            ImGui.SetNextItemWidth(halfWidth);
            if (ImGui.InputTextWithHint("##SearchExpansion", this.loc.GetString("UI_VanillaWindow_SearchExp"), ref searchExpansion, 128)) {
                this.presenter.SearchExpansion = searchExpansion;
            }

            ImGui.SameLine();

            ImGui.SetNextItemWidth(halfWidth);
            if (ImGui.InputTextWithHint("##SearchOrigin", this.loc.GetString("UI_VanillaWindow_SearchOrigin"), ref searchOrigin, 128)) {
                this.presenter.SearchOrigin = searchOrigin;
            }

            ImGui.Spacing(); ImGui.Separator(); ImGui.Spacing();

            var filteredItems = this.presenter.FilteredItems;

            if (ImGui.BeginChild("VanillaItemsList", new Vector2(0, 0), true)) {
                if (filteredItems.Count == 0) {
                    ImGui.Spacing();
                    ImGui.TextDisabled(this.loc.GetString("UI_VanillaWindow_NoResults"));
                } else {
                    // Virtualize the list: only render rows currently visible in the scroll viewport
                    float rowHeight = 40f + (ImGui.GetStyle().ItemSpacing.Y * 3f) + 1f;
                    float scrollY = ImGui.GetScrollY();
                    float visibleHeight = ImGui.GetWindowHeight();

                    int startIndex = System.Math.Max(0, (int)(scrollY / rowHeight) - 2);
                    int endIndex = System.Math.Min(filteredItems.Count, (int)((scrollY + visibleHeight) / rowHeight) + 3);

                    if (startIndex > 0) {
                        ImGui.Dummy(new Vector2(0, startIndex * rowHeight));
                    }

                    for (int i = startIndex; i < endIndex; i++) {
                        var item = filteredItems[i];
                        ImGui.PushID($"vanilla_{item.ItemId}");

                        ImGui.BeginGroup();
                        if (item.IconId > 0) {
                            var iconWrap = this.textureProvider.GetFromGameIcon(new GameIconLookup(item.IconId)).GetWrapOrDefault();
                            if (iconWrap != null) {
                                ImGui.Image(iconWrap.Handle, new Vector2(40, 40));
                                ImGui.SameLine();
                            } else {
                                ImGui.Dummy(new Vector2(40, 40));
                                ImGui.SameLine();
                            }
                        } else {
                            ImGui.Dummy(new Vector2(40, 40));
                            ImGui.SameLine();
                        }

                        Vector2 textPos = ImGui.GetCursorPos();
                        ImGui.SetCursorPos(new Vector2(textPos.X, textPos.Y + 2));
                        ImGui.TextUnformatted(item.Name);

                        if (item.EquipLevel > 0 || item.ItemLevel > 0) {
                            ImGui.SameLine();
                            ImGui.SetCursorPosY(textPos.Y + 2);
                            ImGui.TextDisabled($"(Niv. {item.EquipLevel} - iLvl {item.ItemLevel})");
                        }

                        ImGui.SetCursorPos(new Vector2(textPos.X, textPos.Y + 18));
                        ImGui.TextDisabled($"{item.ExpansionName} | {item.Origin}");
                        ImGui.EndGroup();

                        // Glamourer Context Menu anchored to the full item info group
                        if (ImGui.BeginPopupContextItem($"vanilla_ctx_{item.ItemId}")) {
                            if (ImGui.Selectable(this.loc.GetString("UI_ContextMenu_EquipGlamourer"))) {
                                this.presenter.EquipItemInGame(item.ItemId);
                            }
                            ImGui.EndPopup();
                        }
                        if (ImGui.IsItemHovered()) {
                            ImGui.SetTooltip(this.loc.GetString("UI_ContextMenu_Tooltip"));
                        }

                        ImGui.SameLine(ImGui.GetWindowWidth() - 90);
                        ImGui.SetCursorPosY(textPos.Y + 6);

                        if (ImGui.Button(this.loc.GetString("UI_VanillaWindow_BtnChoose"))) {
                            this.presenter.SelectReplacement(item.ModelId);
                        }

                        ImGui.PopID();
                        ImGui.Spacing(); ImGui.Separator(); ImGui.Spacing();
                    }

                    int remainingRows = filteredItems.Count - endIndex;
                    if (remainingRows > 0) {
                        ImGui.Dummy(new Vector2(0, remainingRows * rowHeight));
                    }
                }
            }
            ImGui.EndChild();
        }
        ImGui.End();
    }
}