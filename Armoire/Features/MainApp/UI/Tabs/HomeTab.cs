namespace Armoire.Features.MainApp.UI.Tabs;

using Armoire.Core.Localization;
using Armoire.Features.MainApp.Presentation;
using Dalamud.Bindings.ImGui;
using System.Numerics;

public class HomeTab {
    private readonly ILocalizationService loc;
    private readonly IMainWindowPresenter presenter;

    public HomeTab(ILocalizationService loc, IMainWindowPresenter presenter) {
        this.loc = loc;
        this.presenter = presenter;
    }

    public void Draw() {
        ImGui.Spacing();
        // Render the collection summary sentence
        ImGui.TextWrapped(string.Format(this.loc.GetString("Main_HomeSummary"),
            this.presenter.TotalInstalledMods,
            this.presenter.ConfiguredMods,
            this.presenter.ActiveMods,
            this.presenter.MainCollectionName));
        ImGui.Spacing();

        // We check if there are ANY conflicts in the game before drawing the section
        if (this.presenter.IgnoredConflictsCount > 0) {

            // 1. ALWAYS draw the search bar
            string query = this.presenter.HomeSearchQuery;
            ImGui.SetNextItemWidth(ImGui.GetContentRegionAvail().X);
            if (ImGui.InputTextWithHint("##searchHome", this.loc.GetString("Conflict_SearchHint"), ref query, 256)) {
                this.presenter.HomeSearchQuery = query;
            }
            ImGui.Spacing();

            // 2. Retrieve the dynamically filtered list
            var conflicts = this.presenter.CurrentConflicts;

            // 3. Draw the table OR the "No results" message based on the filter
            if (conflicts.Count > 0) {
                ImGui.TextColored(new Vector4(1.0f, 0.6f, 0.0f, 1.0f), string.Format(this.loc.GetString("Main_HomeConflicts"), conflicts.Count));
                ImGui.Spacing();

                if (ImGui.BeginTable("ConflictsTable", 3, ImGuiTableFlags.Borders | ImGuiTableFlags.RowBg | ImGuiTableFlags.ScrollY | ImGuiTableFlags.Resizable)) {
                    ImGui.TableSetupScrollFreeze(0, 1);
                    ImGui.TableSetupColumn(this.loc.GetString("Conflict_ColVictim"), ImGuiTableColumnFlags.WidthStretch);
                    ImGui.TableSetupColumn(this.loc.GetString("Conflict_ColWinners"), ImGuiTableColumnFlags.WidthStretch);
                    ImGui.TableSetupColumn(this.loc.GetString("Conflict_ColAction"), ImGuiTableColumnFlags.WidthFixed, 150f);
                    ImGui.TableHeadersRow();

                    foreach (var mod in conflicts) {
                        ImGui.TableNextRow();

                        // Column 1: Victim Mod Name
                        ImGui.TableNextColumn();
                        ImGui.TextUnformatted(mod.Name);

                        // Column 2: Overwritten By (Winners)
                        ImGui.TableNextColumn();
                        ImGui.TextColored(new Vector4(1.0f, 0.4f, 0.0f, 1.0f), string.Join(", ", mod.OverwrittenBy));

                        // Column 3: Resolution Action Button
                        ImGui.TableNextColumn();
                        if (ImGui.Button($"{this.loc.GetString("Main_HomeResolveBtn")}##{mod.Id}")) {
                            this.presenter.OpenConflictResolution(mod.Id);
                        }
                    }
                    ImGui.EndTable();
                }
            } else {
                ImGui.TextDisabled(this.loc.GetString("Main_HomeNoMatch"));
            }
        } else {
            ImGui.TextColored(new Vector4(0.2f, 1.0f, 0.2f, 1.0f), this.loc.GetString("Main_HomeNoConflicts"));
        }
    }
}