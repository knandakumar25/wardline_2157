using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Wardline;

/// <summary>
/// Autoload: campaign save slots and account settings. Saves are local (<see cref="SaveStore"/>). At
/// start-up the settings documents and slot list are loaded and <see cref="AccountLoaded"/> fires.
/// Failures are reported in <see cref="LastStorageError"/>.
/// </summary>
public partial class SessionManager : Node
{
    /// <summary>Raised after the account's data loaded (true) or after sign-out (false).</summary>
    [Signal] public delegate void AccountLoadedEventHandler(bool signedIn);

    /// <summary>The running autoload.</summary>
    public static SessionManager Instance { get; private set; }

    /// <summary>Most recent save failure in player-safe words; empty after a success.</summary>
    public string LastStorageError { get; private set; } = "";

    /// <summary>The selected campaign slot id, or -1 for none (direct scene play saves nothing).</summary>
    public int CurrentSessionId { get; set; } = -1;

    /// <summary>The selected slot's summary in the shape the menus use.</summary>
    public Godot.Collections.Dictionary CurrentSessionData { get; set; } = new();

    private List<SaveStore.SaveSlot> _slots = new();

    /// <summary>True when the player is ready and their account data has loaded.</summary>
    public bool AccountReady => AuthManager.Instance is { CurrentUser.Count: > 0 } && AccountDocs.Loaded;

    /// <summary>Registers the singleton.</summary>
    public override void _EnterTree() => Instance = this;

    /// <summary>Follows start-up of the local player once the tree is up.</summary>
    public override void _Ready() => Callable.From(ConnectAuth).CallDeferred();

    /// <summary>Connects to the profile signal.</summary>
    private void ConnectAuth()
    {
        if (AuthManager.Instance == null)
            return;
        AuthManager.Instance.ProfileUpdated -= OnAuthChanged;
        AuthManager.Instance.ProfileUpdated += OnAuthChanged;
    }

    /// <summary>Stops following sign-in changes.</summary>
    public override void _ExitTree()
    {
        if (AuthManager.Instance != null)
            AuthManager.Instance.ProfileUpdated -= OnAuthChanged;
        if (Instance == this)
            Instance = null;
    }

    /// <summary>Loads the account after sign-in; clears everything after sign-out.</summary>
    private void OnAuthChanged()
    {
        if (AuthManager.Instance.CurrentUser.Count > 0)
        {
            LoadAccount();
            return;
        }
        AccountDocs.Clear();
        _slots = new List<SaveStore.SaveSlot>();
        ClearSelection();
        if (IsInsideTree())
            EmitSignal(SignalName.AccountLoaded, false);
    }

    /// <summary>Fetches the documents and slot list; false when the store cannot be read.</summary>
    public bool LoadAccount()
    {
        SaveStore store = SaveStore.Current;
        store.LastError = "";
        Dictionary<string, string> docs = store.GetAccountDocs();
        List<SaveStore.SaveSlot> slots = store.ListSlots();
        if (store.LastError.Length > 0)
        {
            LastStorageError = store.LastError;
            GD.PushError($"SessionManager: account load failed ({store.LastError}).");
            return false;
        }
        AccountDocs.ReplaceAll(docs);
        _slots = slots;
        LastStorageError = "";
        if (IsInsideTree())
            EmitSignal(SignalName.AccountLoaded, true);
        return true;
    }

    /// <summary>The dictionary shape the menus use for one slot.</summary>
    private static Godot.Collections.Dictionary RowOf(SaveStore.SaveSlot slot) => new()
    {
        { "id", slot.Id }, { "character", slot.Character }, { "current_level", slot.CurrentLevel },
        { "total_score", slot.TotalScore }, { "collectables", slot.Collectables },
        { "created_at", slot.CreatedAt }, { "last_played", slot.LastPlayed },
    };

    /// <summary>Records a failure and logs it without details.</summary>
    private void Fail(SaveStore store, string action)
    {
        LastStorageError = store.LastError.Length > 0 ? store.LastError : "The save service could not be reached. Retry.";
        GD.PushError($"SessionManager: {action} failed.");
    }

    /// <summary>Forgets the selected campaign.</summary>
    private void ClearSelection()
    {
        CurrentSessionId = -1;
        CurrentSessionData = new Godot.Collections.Dictionary();
    }

    /// <summary>Creates a campaign slot and selects it; returns -1 on failure.</summary>
    public int CreateNewSession(string characterName)
    {
        SaveStore store = SaveStore.Current;
        store.LastError = "";
        SaveStore.SaveSlot slot = store.CreateSlot(characterName);
        if (slot == null)
        {
            Fail(store, "creating a campaign");
            return -1;
        }
        _slots.Insert(0, slot);
        CurrentSessionId = slot.Id;
        CurrentSessionData = RowOf(slot);
        LastStorageError = "";
        return slot.Id;
    }

    /// <summary>The campaigns, newest first; empty on failure.</summary>
    public Godot.Collections.Array<Godot.Collections.Dictionary> GetAllSessions()
    {
        var result = new Godot.Collections.Array<Godot.Collections.Dictionary>();
        SaveStore store = SaveStore.Current;
        store.LastError = "";
        List<SaveStore.SaveSlot> slots = store.ListSlots();
        if (store.LastError.Length > 0)
        {
            Fail(store, "listing campaigns");
            return result;
        }
        _slots = slots;
        foreach (SaveStore.SaveSlot slot in _slots)
            result.Add(RowOf(slot));
        LastStorageError = "";
        return result;
    }

    /// <summary>One campaign summary; empty when absent or unavailable.</summary>
    public Godot.Collections.Dictionary GetSession(int sessionId)
    {
        SaveStore store = SaveStore.Current;
        store.LastError = "";
        SaveStore.SlotSnapshot snapshot = store.GetSlot(sessionId);
        if (snapshot != null)
            return RowOf(snapshot.Slot);
        if (store.LastError.Length > 0)
            Fail(store, "reading a campaign");
        return new Godot.Collections.Dictionary();
    }

    /// <summary>Selects an existing campaign.</summary>
    public bool LoadSession(int sessionId)
    {
        Godot.Collections.Dictionary data = GetSession(sessionId);
        if (data.Count == 0)
            return false;
        CurrentSessionId = sessionId;
        CurrentSessionData = data;
        return true;
    }

    /// <summary>Adds score and collectibles and advances the saved mission (never lowers it).</summary>
    public void UpdateSession(int sessionId, int level, int scoreIncrement, int collectablesIncrement)
    {
        SaveStore.CommitResult result = SlotTransaction.Run(SaveStore.Current, sessionId, snapshot => new SaveStore.SlotCommit(snapshot.Slot.Revision)
        {
            LevelAtLeast = Math.Clamp(level, 1, 99),
            ScoreAdd = Math.Max(0, scoreIncrement),
            CollectablesAdd = Math.Max(0, collectablesIncrement),
        });
        if (result.Outcome is SaveStore.CommitOutcome.Committed or SaveStore.CommitOutcome.AlreadyCommitted)
        {
            LastStorageError = "";
            if (sessionId == CurrentSessionId && result.Snapshot != null)
                CurrentSessionData = RowOf(result.Snapshot.Slot);
        }
        else
        {
            LastStorageError = result.Error.Length > 0 ? result.Error : "The campaign could not be saved. Retry.";
        }
    }

    /// <summary>Deletes one campaign and clears the selection if it was selected.</summary>
    public void DeleteSession(int sessionId)
    {
        SaveStore store = SaveStore.Current;
        store.LastError = "";
        store.DeleteSlot(sessionId);
        if (store.LastError.Length > 0)
        {
            Fail(store, "deleting a campaign");
            return;
        }
        _slots = _slots.Where(slot => slot.Id != sessionId).ToList();
        if (sessionId == CurrentSessionId)
            ClearSelection();
        LastStorageError = "";
    }

    /// <summary>Deletes all campaigns and clears the selection.</summary>
    public void DeleteAllSessions()
    {
        SaveStore store = SaveStore.Current;
        store.LastError = "";
        store.DeleteAllSlots();
        if (store.LastError.Length > 0)
        {
            Fail(store, "deleting campaigns");
            return;
        }
        _slots = new List<SaveStore.SaveSlot>();
        ClearSelection();
        LastStorageError = "";
    }

    /// <summary>True when the account has campaigns (from the last load; no disk read).</summary>
    public bool HasSessions() => AccountReady && _slots.Count > 0;

    /// <summary>A saved ISO timestamp to minute precision for the menu.</summary>
    public string FormatDatetime(string value)
    {
        if (string.IsNullOrEmpty(value))
            return "Unknown";
        string formatted = value.Replace("T", " ");
        string[] parts = formatted.Split(':');
        return parts.Length >= 2 ? parts[0] + ":" + parts[1] : formatted;
    }

    /// <summary>A settings document; empty before the account loads or when the text is not JSON.</summary>
    public Godot.Collections.Dictionary ReadState(string key)
    {
        Variant parsed = Json.ParseString(AccountDocs.Has(key) ? AccountDocs.GetDoc(key) : "{}");
        if (parsed.VariantType == Variant.Type.Dictionary)
            return parsed.AsGodotDictionary();
        GD.PushError("Account settings could not be read.");
        return new Godot.Collections.Dictionary();
    }

    /// <summary>Saves a settings document; false when no account is loaded.</summary>
    public bool WriteState(string key, Godot.Collections.Dictionary value) => WriteStateJson(key, Json.Stringify(value));

    /// <summary>Like <see cref="WriteState"/>, for callers that hold JSON text.</summary>
    public bool WriteStateJson(string key, string json)
    {
        if (!AccountReady)
            return false;
        AccountDocs.SetDoc(key, json);
        SaveStore store = SaveStore.Current;
        store.LastError = "";
        store.PutAccountDoc(key, json);
        if (store.LastError.Length == 0)
            LastStorageError = "";
        else
            Fail(store, $"saving {key}");
        return true;
    }

    /// <summary>Test hook: routes saves to a fresh in-memory store so tests never touch real saves.</summary>
    public void UseInMemoryStoreForTests() => SaveStore.Current = new InMemorySaveStore();

    /// <summary>Test hook: restores the real local file store.</summary>
    public void UseServiceStore() => SaveStore.Current = LocalSaveStore.OpenDefault();
}
