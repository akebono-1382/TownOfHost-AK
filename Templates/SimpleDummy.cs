using System.Linq;
using UnityEngine;

namespace TownOfHost.Modules;

public sealed class SimpleDummy : CustomNetObject, IKillableDummy
{
    private readonly string _name;
    private readonly int _colorId;
    private readonly Vector2 _pos;
    private readonly PlayerControl _follow;        // nullでなければその人に追従
    private readonly byte[] _visibleTo;            // nullなら全員に見える
    private readonly bool _keepOnMeeting;
    private readonly bool _killable;

    protected override bool IsDynamic => _follow != null;

    public SimpleDummy(
        Vector2 position,
        string name = "Dummy",
        int colorId = 0,
        PlayerControl follow = null,
        byte[] visibleTo = null,
        bool keepOnMeeting = false,
        bool killable = false)
    {
        _pos = position;
        _name = name;
        _colorId = colorId;
        _follow = follow;
        _visibleTo = visibleTo;
        _keepOnMeeting = keepOnMeeting;
        _killable = killable;
        CreateNetObject(position);   // ロビー・終了画面では何も起きない
    }

    protected override void OnCreated()
    {
        if (PlayerControl == null) return;

        // BeaconDummyと同じ手順で色を適用(ホストの色は元に戻す)
        var host = PlayerControl.LocalPlayer;
        byte hostColor = (byte)(host?.Data?.DefaultOutfit.ColorId ?? 0);

        PlayerControl.RpcSetColor((byte)_colorId);
        if (host != null) host.RpcSetColor(hostColor);
        PlayerControl.RawSetColor((byte)_colorId);

        SetName(_name);
        SnapToPosition(_pos);

        // 見せる相手を限定する場合、それ以外には非表示にする
        if (_visibleTo != null)
        {
            foreach (var pc in PlayerCatch.AllPlayerControls)
            {
                if (pc.notRealPlayer) continue;
                if (!_visibleTo.Contains(pc.PlayerId))
                    Hide(pc);
            }
        }

        var captured = PlayerControl;
        _ = new LateTask(() =>
        {
            if (captured != null) captured.RawSetColor((byte)_colorId);
        }, 0.15f, "SimpleDummy.ApplyColor", true);
    }

    protected override void OnFixedUpdate()
    {
        if (_follow != null)
        {
            if (_follow.Data == null || _follow.Data.IsDead) { Despawn(); return; }
            Position = _follow.GetTruePosition();
        }
        base.OnFixedUpdate();
    }

    public override void OnMeeting()
    {
        if (_keepOnMeeting) return;
        base.OnMeeting();   // 既定ではDespawn
    }

    public void OnKilled(PlayerControl killer)
    {
        if (_killable) Despawn();
    }
}