using Godot;
using System;
using System.Collections.Generic;

namespace OstatniaLawka;

/// Mapa „Aula”: tylna ściana sali znika, a za nią rośnie amfiteatralna galeria z widownią, boazerią i portretami.
/// Przód sali (tablica, okna, drzwi, biurko, ławki, trasy prowadzącego) zostaje nietknięty. Na obu mapach puste ławki dostają statystów.
public partial class OnlineRoom
{
    const float HallZ = 5f, HallEnd = 8f, HallRise = 0.4f, HallTop = 3.8f, HallAisle = 2.9f;
    const int HallTiers = 3;

    Node3D? _hall;
    readonly List<(StudentModel m, Vector3 pos, int seed)> _crowd = new();
    readonly List<(MultiMesh mm, int i, Transform3D t)> _hallCut = new();
    readonly List<Node3D> _hallHid = new();
    float _hallT;
    int _hallFrame;

    static Vector3 HV(float x, float y, float z) => new(x, y, z);

    void HallBegin(ClassLink link)
    {
        HallRestore();
        var m = link.Match;
        var taken = new List<Vector3>();
        for (int i = 0; i < Seats; i++) if (m.Class[i].Peer != 0) taken.Add(LessonMatch.Chair(i));
        _game.Students.HallFill(taken.ToArray());
        _hallT = 0f;
        if (!m.Aula) return;
        if (_hall == null) BuildHall();
        _hall!.Visible = true;
        foreach (var c in _crowd) c.m.ResetPose(c.seed);
        HallCutWall();
    }

    void HallView(ClassLink link, float dt)
    {
        _game.Students.HallTick(dt);
        if (_hall is not { Visible: true }) return;
        _hallT += dt;
        _hallFrame++;
        // widownia animuje się na zmianę, co drugą klatkę
        for (int i = _hallFrame & 1; i < _crowd.Count; i += 2)
            Students.HallIdle(_crowd[i].m, _crowd[i].seed, _hallT, _crowd[i].pos, dt * 2f);
    }

    void HallClear()
    {
        HallRestore();
        _game.Students.HallOff();
    }

    void HallRestore()
    {
        if (_hall != null) _hall.Visible = false;
        foreach (var c in _hallCut) if (IsInstanceValid(c.mm)) c.mm.SetInstanceTransform(c.i, c.t);
        foreach (var n in _hallHid) if (IsInstanceValid(n)) n.Visible = true;
        _hallCut.Clear();
        _hallHid.Clear();
    }

    /// Chowa tylną ścianę z szafą i planszą: klocki z MultiMeshów sali lądują pod podłogą i wracają w HallRestore.
    void HallCutWall()
    {
        static bool Back(Vector3 o) => o.Z > 4.4f && o.Z < 5.35f && Mathf.Abs(o.X) < 3.7f && o.Y > -0.1f && o.Y < 3.3f;
        foreach (var child in _game.Room.GetChildren())
        {
            if (child is MultiMeshInstance3D { Multimesh: { } mm })
            {
                for (int i = 0; i < mm.InstanceCount; i++)
                {
                    var t = mm.GetInstanceTransform(i);
                    if (!Back(t.Origin)) continue;
                    _hallCut.Add((mm, i, t));
                    mm.SetInstanceTransform(i, new Transform3D(Basis.FromScale(Vector3.One * 0.001f), HV(0f, -40f, 0f)));
                }
            }
            else if (child is Node3D n and not Light3D and not GpuParticles3D && n.Visible && Back(n.Position))
            {
                n.Visible = false;
                _hallHid.Add(n);
            }
        }
    }

    void BuildHall()
    {
        var root = _hall = MeshKit.Pivot(this, Vector3.Zero, "Aula");
        var b = new ClassroomProps.Batch();
        Color wall = Palette.WallUpper, wood = Palette.Wood, dark = Palette.WoodDark, stone = Palette.Ceiling;
        Color carpet = new("7a2f2f"), gold = new("c9a227"), crimson = new("8c2430");
        const float w = Layout.HalfW;

        // bryła galerii: ściany, wyższy strop i belka na styku ze stropem sali
        b.Slab(-w - 0.25f, -w, 0f, HallTop, HallZ, HallEnd + 0.25f, wall);
        b.Slab(w, w + 0.25f, 0f, HallTop, HallZ, HallEnd + 0.25f, wall);
        b.Slab(-w - 0.25f, w + 0.25f, 0f, HallTop, HallEnd, HallEnd + 0.25f, wall);
        b.Slab(-w - 0.25f, w + 0.25f, HallTop, HallTop + 0.2f, HallZ + 0.25f, HallEnd + 0.25f, stone);
        b.Slab(-w - 0.25f, w + 0.25f, 3.12f, HallTop, HallZ + 0.25f, HallZ + 0.42f, dark);
        b.Slab(-w, w, HallTop - 0.12f, HallTop, HallEnd - 0.1f, HallEnd, stone, false);

        // boazeria wzdłuż ścian
        b.Slab(-w, -w + 0.03f, 0f, 2.4f, HallZ, HallEnd, wood, false);
        b.Slab(w - 0.03f, w, 0f, 2.4f, HallZ, HallEnd, wood, false);
        b.Slab(-w, w, 0f, 2.4f, HallEnd - 0.03f, HallEnd, wood, false);
        b.Slab(-w, -w + 0.05f, 2.4f, 2.47f, HallZ, HallEnd, dark, false);
        b.Slab(w - 0.05f, w, 2.4f, 2.47f, HallZ, HallEnd, dark, false);
        b.Slab(-w, w, 2.4f, 2.47f, HallEnd - 0.05f, HallEnd, dark, false);

        var r = new Random(431);
        for (int k = 0; k < HallTiers; k++)
        {
            float fy = HallRise * (k + 1), z = HallZ + k, low = fy - HallRise;
            b.Slab(-w, w, low, fy - 0.02f, z, HallEnd, dark);
            b.Slab(-w, w, fy - 0.02f, fy, z, Mathf.Min(z + 1f, HallEnd), carpet, false);
            b.Slab(HallAisle, w, low, low + HallRise * 0.5f, z - 0.5f, z, dark);                      // półstopień w przejściu
            b.Slab(HallAisle, w, low + HallRise * 0.5f - 0.02f, low + HallRise * 0.5f + 0.002f, z - 0.5f, z, carpet, false);

            // pulpit z przedpiersiem i ławka: wymiary jak ławka i krzesło w sali, więc modele siedzą bez poprawek
            b.Slab(-w, HallAisle, low, fy + 0.72f, z, z + 0.04f, wood);
            b.Slab(-w, HallAisle, fy + 0.72f, fy + 0.75f, z - 0.02f, z + 0.4f, dark);
            b.Slab(HallAisle - 0.06f, HallAisle, low, fy + 0.75f, z, z + 0.4f, wood);
            b.Slab(-w + 0.05f, HallAisle - 0.1f, fy + 0.4f, fy + 0.45f, z + 0.55f, z + 0.93f, wood);
            b.Slab(-w + 0.05f, HallAisle - 0.1f, fy + 0.3f, fy + 0.86f, z + 0.93f, z + 0.97f, wood);
            for (float x = -3.9f; x < HallAisle; x += 1.1f) b.Slab(x, x + 0.05f, fy, fy + 0.4f, z + 0.58f, z + 0.93f, dark);

            for (int i = 0; i < 6; i++)
            {
                var look = Students.HallLook(r);
                if (r.Next(7) == 0) continue;                                                   // kilka wolnych miejsc
                var pos = HV(-3.45f + 1.1f * i + (k % 2) * 0.3f, fy, z + 0.75f);
                var model = new StudentModel { Name = $"Widz_{k}_{i}", Position = pos };
                root.AddChild(model);
                model.Build(look);
                _crowd.Add((model, pos, 200 + _crowd.Count * 7));
            }
        }

        // przedpiersie pierwszego rzędu od strony sali: kasetony i złota dewiza
        b.Slab(-w, HallAisle, 0f, 0.13f, HallZ - 0.02f, HallZ, dark, false);
        b.Slab(-w, HallAisle, 1.0f, 1.1f, HallZ - 0.02f, HallZ, dark, false);
        for (float x = -w; x <= HallAisle; x += 1.15f) b.Slab(x, x + 0.07f, 0.13f, 1.0f, HallZ - 0.015f, HallZ, dark, false);
        ClassroomProps.Text(root, "SAPERE  AUDE", 0.15f, gold, HV(-0.55f, 0.58f, HallZ - 0.006f), HV(0f, 180f, 0f)).Shaded = true;

        // poręcz przy schodach
        b.Tube(HV(w - 0.08f, 0.95f, HallZ - 0.4f), HV(w - 0.08f, 0.95f + HallRise * HallTiers, HallEnd - 0.4f), 0.022f, gold);

        // tylna ściana: pilastry, portrety rektorów w złotych ramach
        for (int i = -2; i <= 2; i++)
        {
            float x = i * 1.9f;
            if (i < 2)
            {
                float px = x + 0.95f;
                b.Slab(px - 0.11f, px + 0.11f, 2.47f, HallTop - 0.24f, HallEnd - 0.06f, HallEnd, stone, false);
                b.Slab(px - 0.15f, px + 0.15f, HallTop - 0.24f, HallTop - 0.12f, HallEnd - 0.08f, HallEnd, gold, false);
            }
            if (Mathf.Abs(i) == 2) continue;
            var c = HV(x, 3.02f, HallEnd - 0.03f);
            b.Box(HV(0.66f, 0.82f, 0.04f), gold, c, default, false);
            b.Box(HV(0.54f, 0.70f, 0.046f), new Color(i == 0 ? "2d3a34" : "3a2c26"), c, default, false);
            b.Put(b.BallM, MeshKit.Mat(Palette.Skin[(i + 2) % 3]), ClassroomProps.Xf(c + HV(0f, 0.1f, -0.024f), HV(0.19f, 0.24f, 0.012f)), false);
            b.Put(b.BallM, MeshKit.Mat(i == 0 ? crimson : Palette.Ink), ClassroomProps.Xf(c + HV(0f, -0.2f, -0.024f), HV(0.42f, 0.34f, 0.012f)), false);
            b.Box(HV(0.3f, 0.05f, 0.01f), gold, c + HV(0f, -0.47f, 0f), default, false);
        }

        // chorągwie wydziałowe na ścianach bocznych
        for (int s = -1; s <= 1; s += 2)
            for (int j = 0; j < 2; j++)
            {
                float x = s * (w - 0.045f), z = 5.9f + j * 1.3f;
                b.Slab(x - 0.012f, x + 0.012f, 2.62f, 3.55f, z - 0.27f, z + 0.27f, j == 0 ? crimson : new Color("27456b"), false);
                b.Slab(x - 0.016f, x + 0.016f, 2.62f, 2.7f, z - 0.27f, z + 0.27f, gold, false);
                b.Tube(HV(x, 3.57f, z - 0.33f), HV(x, 3.57f, z + 0.33f), 0.014f, gold, false);
            }

        // kule lamp pod stropem galerii
        var glow = MeshKit.Mat(new Color("fff0d0"), 0.6f, 0f, 1.6f);
        foreach (float x in new[] { -2.2f, 1.4f })
        {
            b.Tube(HV(x, HallTop, 6.6f), HV(x, 3.42f, 6.6f), 0.01f, gold, false);
            b.Put(b.BallM, glow, ClassroomProps.Xf(HV(x, 3.3f, 6.6f), Vector3.One * 0.3f), false);
            root.AddChild(new OmniLight3D
            {
                Position = HV(x, 3.1f, 6.5f), OmniRange = 5.5f, OmniAttenuation = 0.6f, LightEnergy = 0.9f, LightColor = new Color("ffe9c8"),
                LightSpecular = 0.1f, LightVolumetricFogEnergy = 0f, ShadowEnabled = false,
            });
        }

        // przód sali: pilastry po bokach ściany z tablicą
        for (int s = -1; s <= 1; s += 2)
        {
            float x = s * 3.55f, z0 = -Layout.HalfL;
            b.Slab(x - 0.17f, x + 0.17f, 0f, 0.16f, z0, z0 + 0.1f, stone, false);
            b.Slab(x - 0.13f, x + 0.13f, 0.16f, 2.93f, z0, z0 + 0.07f, stone, false);
            b.Slab(x - 0.18f, x + 0.18f, 2.93f, 3.08f, z0, z0 + 0.11f, gold, false);
        }
        b.Flush(root);
    }
}
