using Godot;

namespace Wardline;

/// <summary>Player 2 in the missions: joining, the shared camera, the tether and getting back up.</summary>
public abstract partial class Mission3D
{
    /// <summary>Seconds before a downed player gets back up beside the one still standing.</summary>
    public const float ReviveAfter = 6;

    /// <summary>The furthest player 2 can be from player 1 on a shared screen, in metres.</summary>
    public const float Tether = 13;

    /// <summary>Player 2's hero, or null when one person is playing.</summary>
    public StreetHero Partner => Hero.Partner;

    /// <summary>Online play, or null. Set before the mission enters the tree, or from the command line.</summary>
    public NetPlay Net;

    private Label3D _tag;

    /// <summary>Online: true on a server, so the speech queue passes its lines on.</summary>
    public void Spoke(string cue)
    {
        if (Net is { Server: true })
            Net.SendCue(cue);
    }

    /// <summary>Game: plays a voiced line the server's mission queued.</summary>
    public void SpeakCue(string cue)
    {
        // The server has already decided it is due, even if this game heard it before a retry.
        Speech.Forget(cue);
        Speech.Enqueue(cue);
    }
    private float _heroDown, _partnerDown;

    /// <summary>Brings player 2's hero in or out to match who is playing.</summary>
    private void SyncPartner()
    {
        bool wanted = Net?.PartnerPresent ?? CoOp.Active;
        if (wanted == (Partner != null))
            return;
        if (wanted)
        {
            var partner = new StreetHero { Name = "Partner", Player = 2, Puppet = Net is { Server: false }, Position = Hero.Position + new Vector3(0, 0, 1.6f) };
            AddChild(partner);
            partner.Become(CoOp.NextOperative("", Hero.Profile.DisplayName));
            partner.Restore(partner.Position);
            partner.AddCollisionExceptionWith(Hero);
            Hero.AddCollisionExceptionWith(partner);
            partner.AbilityUsed += OnAbility;
            partner.SpecialUsed += name => Say(name, 1.5f);
            partner.Fell += () =>
            {
                if (Hero.Defeated)
                    FailMission();
                else
                    _partnerDown = ReviveAfter;
            };
            _tag = new Label3D { Position = Vector3.Up * 2.4f, Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FontSize = 64, PixelSize = 0.006f, OutlineSize = 12 };
            partner.AddChild(_tag);
            Hero.Partner = partner;
        }
        else
        {
            Partner.QueueFree();
            Hero.Partner = null;
            _tag = null;
            if (Hero.Defeated && _respawn <= 0)
                FailMission();
        }
    }

    /// <summary>Holds player 2 near player 1 on a shared screen, gets downed players up and returns what the camera looks at and how far back it sits.</summary>
    private (Vector3 Focus, float Back) UpdatePartner(float step)
    {
        SyncPartner();
        if (Partner == null)
            return (Hero.Position, 1);
        if (Net is { Server: false })
        {
            // The server moves both; this game only follows its own hero.
            _tag.Text = "P2";
            return (Net.Slot == 2 ? Partner.Position : Hero.Position, 1);
        }
        Partner.ProcessMode = Hero.ProcessMode;
        Vector3 apart = Partner.Position - Hero.Position;
        // On one screen the two must stay in view; online each has a camera of their own.
        if (Net == null && apart.Length() > Tether)
            Partner.Position = Hero.Position + apart.Normalized() * Tether;
        if (Hero.Defeated && !Partner.Defeated && (_heroDown -= step) <= 0)
            Hero.Restore(Partner.Position + new Vector3(-1.2f, 0, 0));
        if (Partner.Defeated && !Hero.Defeated && (_partnerDown -= step) <= 0)
            Partner.Restore(Hero.Position + new Vector3(0, 0, 1.6f));
        _tag.Text = Partner.Defeated ? "P2 down" : $"P2  {Mathf.CeilToInt(Partner.Health)}";
        float distance = Hero.Position.DistanceTo(Partner.Position);
        Vector3 focus = Partner.Defeated ? Hero.Position : Hero.Defeated ? Partner.Position : (Hero.Position + Partner.Position) / 2;
        return (focus, 1 + Mathf.Clamp(distance - 6, 0, 8) / 16);
    }
}
