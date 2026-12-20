using Godot;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

/// <summary>
/// The "Side missions" list on the mission select screen. A button in the lower-right corner opens a panel listing every
/// optional operation the player can start (rules in <see cref="SideMissionList"/>). Choosing a row saves which city the
/// world resumes in, prepares the squad for the player's progress, then loads the operation's level; finishing it returns
/// to the open world. Built in code, like the screen's other dialogs, so the authored mission scene stays unchanged.
/// Add one instance to the mission select scene; it creates its own button.
/// </summary>
public partial class SideMissionsPanel : Control
{
	private Button? _opener;
	private Control? _overlay;
	private bool _launching;
	private bool _loading;

	/// <summary>Fills the screen without blocking input, and adds the opener button in the lower-right corner.</summary>
	public override void _Ready()
	{
		Name = "SideMissions";
		SetAnchorsPreset(LayoutPreset.FullRect);
		MouseFilter = MouseFilterEnum.Ignore;
		_opener = new Button { Name = "SideMissionsButton", Text = Tr("Side missions"), CustomMinimumSize = new Vector2(280, 52) };
		_opener.SetAnchorsPreset(LayoutPreset.BottomRight);
		_opener.Position = new Vector2(-320, -92);
		_opener.Pressed += () => { if (_overlay == null && !_loading) _ = OpenAsync(); };
		AddChild(_opener);
	}

	/// <summary>The list for the selected campaign slot, or an empty list with no campaign (preview play) or no Los Angeles record yet.</summary>
	/// <returns>The startable side missions.</returns>
	public static async Task<IReadOnlyList<SideMissionEntry>> LoadEntriesAsync()
	{
		int slot = SessionManager.Instance?.CurrentSessionId ?? -1;
		if (slot <= 0) return Array.Empty<SideMissionEntry>();
		var (home, records) = await WorldStorage.LoadAllRecordsAsync(slot);
		return SideMissionList.Entries(home, name => OperativeRoster.Current.IsUnlocked(name),
			city => records.TryGetValue(city, out var record) ? record : null);
	}

	/// <summary>
	/// Saves the chosen operation's city as the place the world resumes in and prepares the squad for the player's progress.
	/// </summary>
	/// <param name="entry">The row the player chose.</param>
	/// <param name="unlockedMissions">How many campaign missions the player has reached (at least 1).</param>
	/// <returns>The operation's scene path, or null when the campaign slot changed while saving.</returns>
	public static async Task<string?> SelectAsync(SideMissionEntry entry, int unlockedMissions)
	{
		int slot = SessionManager.Instance?.CurrentSessionId ?? -1;
		if (slot <= 0) return null;
		await WorldStorage.SelectCityForOperationAsync(slot, entry.City);
		if (SessionManager.Instance?.CurrentSessionId != slot) return null;
		CampaignProgress.PrepareMission(Math.Max(1, unlockedMissions));
		return entry.Operation.ScenePath;
	}

	/// <summary>Loads the list and shows the panel; a failed save read shows the retry line instead of freezing the screen.</summary>
	private async Task OpenAsync()
	{
		_loading = true;
		IReadOnlyList<SideMissionEntry> entries = Array.Empty<SideMissionEntry>();
		string? error = null;
		try { entries = await LoadEntriesAsync(); }
		catch (Exception failure) when (failure is SaveStoreException or InvalidOperationException)
		{
			error = "Save failed. Retry to continue.";
		}
		_loading = false;
		if (!IsInsideTree()) return;
		Show(entries, error);
	}

	/// <summary>Builds the modal panel: a title, one button per mission (or a message) and Close.</summary>
	/// <param name="entries">The missions to list.</param>
	/// <param name="error">A message to show instead of the list, or null.</param>
	private void Show(IReadOnlyList<SideMissionEntry> entries, string? error)
	{
		_overlay?.QueueFree();
		_overlay = new ColorRect { Name = "SideMissionsPanel", Color = new Color(0, 0, 0, .6f), MouseFilter = MouseFilterEnum.Stop };
		_overlay.SetAnchorsPreset(LayoutPreset.FullRect);
		AddChild(_overlay);

		var panel = new PanelContainer { CustomMinimumSize = new Vector2(1040, 0) };
		panel.SetAnchorsPreset(LayoutPreset.Center);
		panel.GrowHorizontal = GrowDirection.Both;
		panel.GrowVertical = GrowDirection.Both;
		_overlay.AddChild(panel);
		var column = new VBoxContainer();
		column.AddThemeConstantOverride("separation", 6);
		panel.AddChild(column);

		var title = new Label { Text = Tr("Side missions"), HorizontalAlignment = HorizontalAlignment.Center };
		title.AddThemeFontSizeOverride("font_size", 34);
		title.AddThemeColorOverride("font_color", new Color(0f, .9f, 1f));
		column.AddChild(title);

		Button? first = null;
		if (error != null || entries.Count == 0)
		{
			var empty = new Label
			{
				Text = Tr(error ?? "No side missions yet. Finish Mission 1 and visit the open world."),
				HorizontalAlignment = HorizontalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart,
				CustomMinimumSize = new Vector2(0, 80),
			};
			column.AddChild(empty);
		}
		foreach (var entry in entries)
		{
			string state = entry.Clears > 0 ? $"{Tr("Cleared")} x{entry.Clears}" : $"{Tr("New")}  +{entry.Operation.FirstClearSparks} {Tr("Sparks")}";
			var row = new Button
			{
				Name = "Row_" + entry.Operation.Id, CustomMinimumSize = new Vector2(0, 38),
				Text = $"{Tr(entry.Operation.Name)}  -  {Tr(entry.City.DisplayName)}   [{state}]",
			};
			var chosen = entry;
			row.Pressed += () => _ = LaunchAsync(chosen);
			column.AddChild(row);
			first ??= row;
		}
		var close = new Button { Name = "Close", Text = Tr("Close"), CustomMinimumSize = new Vector2(160, 44), SizeFlagsHorizontal = SizeFlags.ShrinkCenter };
		close.Pressed += Close;
		column.AddChild(close);
		(first ?? close).GrabFocus();
	}

	/// <summary>Removes the panel and returns focus to the opener button.</summary>
	private void Close()
	{
		if (_launching) return;
		_overlay?.QueueFree();
		_overlay = null;
		_opener?.GrabFocus();
	}

	/// <summary>Closes the panel on Back/Cancel while it is showing.</summary>
	/// <param name="event">The input event.</param>
	public override void _UnhandledInput(InputEvent @event)
	{
		if (_overlay != null && @event.IsActionPressed("ui_cancel")) { GetViewport().SetInputAsHandled(); Close(); }
	}

	/// <summary>Saves the chosen city, then loads the operation. One launch at a time; a failure shows the retry line.</summary>
	/// <param name="chosen">The row that was pressed.</param>
	private async Task LaunchAsync(SideMissionEntry chosen)
	{
		if (_launching) return;
		_launching = true;
		try
		{
			int reached = (int)(GetNodeOrNull<Node>("/root/Global")?.Get("unlocked_levels") ?? 1);
			string? path = await SelectAsync(chosen, reached);
			if (IsInsideTree() && path != null) LoadingScreen.LoadScene(GetTree(), path);
		}
		catch (Exception failure) when (failure is SaveStoreException or InvalidOperationException)
		{
			_launching = false;
			if (!IsInsideTree()) return;
			Show(Array.Empty<SideMissionEntry>(), "Save failed. Retry to continue.");
			return;
		}
		_launching = false;
	}
}
