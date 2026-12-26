using Godot;
using System;
using T = OstatniaLawka.TeacherModel.Ch;

namespace OstatniaLawka;

/// Gość z sąsiedniej sali: losowy prowadzący z kampanii zagląda przez drzwi przy tablicy (x = 4, z = -4 na obu mapach).
public partial class OnlineRoom
{
    // sala: drzwi otwiera Classroom.SetDoor; aula: drzwi są statyczne, więc nakładamy własne skrzydło i ciemny otwór
    static readonly Vector3 GuOut = new(4.72f, 0f, -3.0f), GuPeek = new(4.42f, 0f, -3.74f), GuCall = new(4.12f, 0f, -3.9f), GuTalk = new(4.2f, 0f, -3.9f);
    const float GuAulaShift = -0.58f;      // w auli gość wychodzi przed lico drzwi (x = 3.78)

    Node3D? _guRoot;
    TeacherModel? _gu;
    Node3D _guLeaf = null!, _guGap = null!;
    Label3D _guSay = null!;
    bool _guOn, _guDoorOpen, _guRoomDoor;
    float _guT, _guAway = 99f, _guDoorA, _guPhase;

    void GuestBegin(int index)
    {
        GuestClear();
        var root = _guRoot = MeshKit.Pivot(this, Vector3.Zero, "Gosc");
        var g = _gu = new TeacherModel { Calm = true };
        root.AddChild(g);
        g.Construct(Levels.All[Math.Clamp(index, 0, Levels.All.Length - 1)].Look);
        g.Position = GuOut;
        g.RotationDegrees = new Vector3(0f, 90f, 0f);      // przodem do sali (-X)
        g.Visible = false;
        g.Neutral();
        g.ChalkInHand = false;
        g.Settle();
        g.Apply(0.016f);

        // aula: otwór w ciemny korytarz i skrzydło na zawiasie od strony tablicy
        var black = MeshKit.NewMat(new Color("0d0b0c"));
        black.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
        _guGap = MeshKit.Pivot(root, new Vector3(3.775f, 1.07f, -4f));
        MeshKit.Add(_guGap, new BoxMesh { Size = new Vector3(0.02f, 2.14f, 1.18f) }, black, Vector3.Zero);
        _guLeaf = MeshKit.Pivot(root, new Vector3(3.74f, 0f, -4.59f));
        MeshKit.Box(_guLeaf, new Vector3(0.04f, 2.14f, 1.18f), new Color("bc8555"), new Vector3(0f, 1.07f, 0.59f));
        MeshKit.Box(_guLeaf, new Vector3(0.052f, 0.55f, 0.86f), new Color("392727"), new Vector3(0f, 1.52f, 0.59f));
        MeshKit.Box(_guLeaf, new Vector3(0.12f, 0.045f, 0.21f), new Color("e3b468"), new Vector3(0f, 0.98f, 1.01f));
        _guGap.Visible = _guLeaf.Visible = false;

        _guSay = new Label3D
        {
            Text = "Psst! Masz listę obecności?", FontSize = 44, PixelSize = 0.004f, OutlineSize = 12, Visible = false,
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, Modulate = new Color("fff3b0"),
        };
        root.AddChild(_guSay);
        _guOn = _guDoorOpen = _guRoomDoor = false;
        _guT = _guDoorA = _guPhase = 0f;
        _guAway = 99f;
    }

    void GuestClear()
    {
        if (_guRoomDoor) _game.Room.SetDoor(false);
        _guRoomDoor = _guDoorOpen = _guOn = false;
        if (_guRoot != null && IsInstanceValid(_guRoot)) _guRoot.QueueFree();
        _guRoot = null;
        _gu = null;
    }

    void GuestView(bool visible, bool talking, float dt)
    {
        var g = _gu;
        if (g == null || _guRoot == null) return;
        bool aula = _hall is { Visible: true };
        var shift = new Vector3(aula ? GuAulaShift : 0f, 0f, 0f);
        _guT += dt;
        _guAway = visible ? 0f : _guAway + dt;
        if (visible != _guOn)
        {
            _guOn = visible;
            _guT = 0f;
            if (visible && !g.Visible) { g.Position = GuOut + shift; g.Settle(); }
        }

        // drzwi: otwierają się przed gościem, zamykają chwilę po jego wycofaniu
        bool door = visible || _guAway < 0.95f;
        if (door != _guDoorOpen)
        {
            _guDoorOpen = door;
            if (!aula || _guRoomDoor) { _game.Room.SetDoor(door); _guRoomDoor = door; }
        }
        _guDoorA = MeshKit.Damp(_guDoorA, door ? 86f : 0f, door ? 6f : 8f, dt);
        _guLeaf.RotationDegrees = new Vector3(0f, -_guDoorA, 0f);
        _guLeaf.Visible = _guGap.Visible = aula && _guDoorA > 0.6f;

        // etap: 0 poza salą, 1 zagląda, 2 przywołuje gestem, 3 rozmawia
        float t = _guT;
        int st = !visible ? 0 : talking ? 3 : t < 0.45f ? 0 : t < 1.9f ? 1 : 2;
        var goal = (st switch { 1 => GuPeek, 2 => GuCall, 3 => GuTalk, _ => GuOut }) + shift;
        var old = g.Position;
        var pos = MeshKit.Damp(old, goal, st == 0 ? 3.2f : 4.5f, dt);
        g.Position = pos;
        float moved = pos.DistanceTo(old), speed = moved / Mathf.Max(dt, 0.0001f);
        bool seen = visible || pos.DistanceTo(goal) > 0.07f;
        g.Visible = seen;
        _guSay.Visible = seen && st == 2;
        if (!seen) return;

        g.Neutral();
        g.ChalkInHand = false;
        Vector3 fwd = Vector3.Left, right = Vector3.Forward, up = Vector3.Up;      // po obrocie o 90°: przód -X, prawa ręka -Z

        // kroki
        _guPhase += moved * 7.5f;
        float amp = Mathf.Clamp(speed / 0.8f, 0f, 1f), sw = Mathf.Sin(_guPhase);
        g.Layer(T.ThighR, sw * g.StepDeg * 0.5f * amp);
        g.Layer(T.ThighL, -sw * g.StepDeg * 0.5f * amp);
        g.Layer(T.KneeR, Mathf.Max(0f, Mathf.Cos(_guPhase)) * g.KneeDeg * 0.35f * amp);
        g.Layer(T.KneeL, Mathf.Max(0f, -Mathf.Cos(_guPhase)) * g.KneeDeg * 0.35f * amp);
        g.Layer(T.HipRoll, sw * g.Waddle * 1.5f * amp);
        g.Layer(T.Shrug, 0.003f * Mathf.Sin(_time * 1.6f));      // oddech

        // wzrok: rozgląda się po sali, potem szuka prowadzącego
        var head = g.HeadPos;
        var boss = G.S.TeacherHead;
        var look = st == 1 ? new Vector3(0.5f, 1.3f, -1f + 3.2f * Mathf.Sin(t * 2.1f)) : boss;
        var d = look - head;
        if (d.LengthSquared() < 0.04f) d = fwd;
        g.LookAtPoint = look;
        g.Goal(T.HeadYaw, Mathf.Clamp(Mathf.RadToDeg(Mathf.Atan2(d.Z, -d.X)), -65f, 65f));
        g.Goal(T.HeadPitch, Mathf.Clamp(Mathf.RadToDeg(Mathf.Atan2(d.Y, new Vector2(d.X, d.Z).Length())), -20f, 20f) * 0.6f);

        switch (st)
        {
            case 1:      // wsuwa głowę za framugę
                g.Goal(T.Lean, 24f);
                g.Goal(T.NeckOut, 12f);
                g.Goal(T.TorsoRoll, 5f);
                g.Goal(T.TorsoYaw, 8f * Mathf.Sin(t * 2.1f));
                g.Goal(T.BrowY, 0.006f);
                g.Mouth = TeacherModel.Lip.Small;
                break;
            case 2:      // „chodź no tu”: dłoń zagarnia do siebie, palce się zwijają
            {
                float w = t * 7f;
                g.Goal(T.Lean, 10f);
                g.Goal(T.NeckOut, 5f);
                g.Goal(T.BrowY, 0.008f);
                g.Goal(T.IkR, 1f);
                g.Goal(T.CurlR, 0.5f + 0.45f * Mathf.Sin(w));
                g.HandR = pos + up * (g.ShoulderY - 0.04f + 0.06f * Mathf.Sin(w)) + fwd * (0.42f + 0.09f * Mathf.Cos(w)) + right * (g.ReachX - 0.12f);
                g.Layer(T.HeadPitch, 4f * Mathf.Sin(w));
                g.Layer(T.HeadRoll, -6f + 2f * Mathf.Sin(t * 1.7f));
                g.Mouth = t % 2.4f < 0.5f ? TeacherModel.Lip.Open : TeacherModel.Lip.Smile;      // „psst!”
                break;
            }
            case 3:      // rozmowa: usta, kiwanie głową, lewa dłoń tłumaczy
            {
                int syl = (int)(t * 7.5f);
                g.Mouth = ((syl * 7 + syl / 3) % 5) switch
                {
                    0 or 3 => TeacherModel.Lip.Open, 1 => TeacherModel.Lip.Small, 2 => TeacherModel.Lip.Smile, _ => TeacherModel.Lip.Flat,
                };
                g.Goal(T.Lean, 5f);
                g.Goal(T.TorsoYaw, 6f * Mathf.Sin(t * 0.9f));
                g.Goal(T.BrowY, 0.004f + 0.004f * Mathf.Sin(t * 2.7f));
                g.Goal(T.IkL, 0.9f);
                g.Goal(T.CurlL, 0.22f);
                g.HandL = pos + up * (g.ShoulderY - 0.27f + 0.07f * Mathf.Sin(t * 3.1f)) + fwd * (0.34f + 0.05f * Mathf.Sin(t * 4.3f))
                    - right * (g.ReachX - 0.1f + 0.07f * Mathf.Sin(t * 2.3f));
                g.Layer(T.Shrug, 0.014f * Mathf.Max(0f, Mathf.Sin(t * 1.3f)));
                g.Layer(T.HeadPitch, 5f * Mathf.Sin(t * 4.2f));
                g.Layer(T.HeadRoll, 4f * Mathf.Sin(t * 1.1f));
                break;
            }
            default:     // wycofuje się z uśmiechem albo dopiero nadchodzi korytarzem
                g.Goal(T.Lean, visible ? 6f : -2f);
                g.Mouth = visible ? TeacherModel.Lip.Flat : TeacherModel.Lip.Smile;
                if (!visible && _guAway < 0.6f) g.Layer(T.HeadPitch, -7f * Mathf.Sin(_guAway * 10.5f));      // skinienie na pożegnanie
                break;
        }
        g.Apply(dt);
        _guSay.Position = g.HeadPos + up * 0.36f + fwd * 0.12f;
    }
}
