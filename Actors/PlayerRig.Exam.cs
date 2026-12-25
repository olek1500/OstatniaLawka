using Godot;

namespace OstatniaLawka;

/// Egzamin: telefon pod ławką w lewej ręce, a w prawej długopis albo vape, i pusty arkusz zamiast zeszytu.
/// Cały stan obrazu z tego pliku jest w spoczynku, gdy G.X.On = false.
public partial class PlayerRig
{
    const float PhoneUp = 0.28f, PhoneDown = 0.18f;
    float _phone;          // 0 = schowany, 1 = na kolanach, ekran widać
    bool _wantPhone;

    /// Telefon w lewej ręce działa razem z vape'em w prawej. Resztę (wdech, wydech, spluwka) robi zwykłe UpdateBreath.
    /// Wszystko, co też potrzebuje lewej ręki (machanie, okno, saszetka, kaszel), najpierw każe schować telefon.
    void UpdateExam(float dt)
    {
        var x = G.X;
        bool busy = G.In.Fan || _fanning || _fan.X > Handover || _pouchT >= 0f || _reachT > 0f || _coughT > 0f;
        _wantPhone = G.In.Phone && !busy && !_aiming && _tube < Handover && _duck < 0.1f && x.Writing <= 0f && !x.Done;
        _phone = Mathf.MoveToward(_phone, _wantPhone ? 1f : 0f, dt / (_wantPhone ? PhoneUp : PhoneDown));
    }

    /// Można sięgnąć po kartkę do machania: telefon schowany, a na kartce nikt już nie pisze.
    bool LeftFree => _phone < Handover && (!G.X.On || G.X.Writing <= 0f && _write.X < Handover);

    /// Arkusz jeszcze nie wrócił na ławkę, więc krzyżyk musi poczekać (Exam patrzy na G.S.Fanning).
    bool SheetInAir => G.X.On && _fan.X > 0.12f;

    // ---------- co wypada po złapaniu ----------
    bool _catchVape = true, _catchPhone;   // na zwykłej lekcji zawsze vape

    /// Wypada to, co było w rękach. Kto miał puste, ten w panice i tak coś upuści: vape'a, jeśli dziś dymił, a jak nie, to telefon.
    void SortCatch()
    {
        _catchPhone = _phone > 0.1f;
        _catchVape = _raise > 0.1f;
        if (_catchPhone || _catchVape) return;
        _catchVape = G.X.Smoked || _pouchT >= 0f || _reachT > 0f || _fan.X > 0.1f;   // lewa ręka zajęta, po telefon nie sięgnie
        _catchPhone = !_catchVape;
    }

    /// Ręce idą w górę dopiero, gdy wszystko z nich wypadło.
    bool HandsEmpty => (!_catchVape || _drop > 0 && _dropT > 0.12f) && (!_catchPhone || _phoneDrop > 0 && _phoneDropT > 0.12f);

    // ---------- pozy egzaminu (policzone i sprawdzone na podglądzie geometrii) ----------
    // Telefon wisi nad udami (ich wierzch: y = 0.58), 7 cm za krawędzią blatu od strony gracza, prostopadle do wzroku.
    // Oko schodzi na y = 0.98 i cofa się o 4 cm: linia wzroku do góry telefonu kończy się na z = 3.85, więc blat (z = 3.77) jej nie przecina.
    static readonly Transform3D PhoneLap = DeviceFrame(new Vector3(-2.505f, 0.668f, 3.915f), new Vector3(-0.052f, 0.485f, -0.873f), new Vector3(0f, 0.875f, 0.485f));
    static readonly Transform3D PhoneStash = DeviceFrame(new Vector3(-2.64f, 0.600f, 4.02f), new Vector3(0.20f, 0.10f, -0.97f), new Vector3(-0.50f, 0.85f, 0f));
    static readonly Vector3 PhoneEye = new(-2.5f, 0.984f, 4.090f);
    const float PhonePitch = -58.9f, PhoneFov = 44f, PhoneSink = 0.24f;   // PhoneSink: o tyle głowa schodzi niżej niż barki
    static readonly Vector3 PhoneArc = new(-2.74f, 0.90f, 3.92f);         // dłoń omija krawędź ławki górą
    // W układzie kamery: przyłapany gracz odruchowo podrywa telefon na widok.
    static readonly Transform3D PhoneStartle = DeviceFrame(new Vector3(-0.10f, -0.135f, -0.40f), new Vector3(-0.18f, 0.95f, -0.25f), new Vector3(0.15f, 0.25f, 0.95f));
    // Vape przy pochylonej głowie, w układzie kamery: wchodzi z prawego dolnego rogu, diody widać, a ekran telefonu zostaje odkryty.
    static readonly Transform3D DeviceLow = DeviceFrame(new Vector3(0.106f, -0.067f, -0.205f), new Vector3(-0.66f, -0.30f, 0.66f), new Vector3(0.10f, 0.75f, 0.60f));
    static readonly Vector3 VapeArc = new(-2.22f, 0.93f, 3.93f);          // to samo co PhoneArc, dla prawej ręki
    // Względem telefonu: dłoń pod spodem, kciuk wzdłuż lewej krawędzi, palce zawinięte za prawą. Ekran zostaje cały odkryty.
    static readonly Transform3D HandOnPhone = HandModel.Frame(new Vector3(-0.020f, -0.034f, -0.0235f), new Vector3(0.82f, 0.56f, -0.16f), new Vector3(-0.56f, 0.82f, 0f), -1f);
    static readonly Transform3D PhoneInHand = HandOnPhone.AffineInverse();

    // Arkusz A4 na ławce, w pikselach obrazka: x w prawo, y ku graczowi.
    const int SheetPw = 288, SheetPh = 407;
    const float SheetW = 0.210f, SheetL = 0.297f, MarkR = 12f;
    static readonly Transform3D SheetRest = new(new Basis(Vector3.Up, Mathf.Pi * 3f / 180f), new Vector3(-2.475f, DeskY + 0.0015f, 3.49f));
    static readonly Transform3D SheetInFan = new(Basis.Identity, new Vector3(0.0225f, 0f, -0.020f));   // względem FanPose: A4 jest większe od zeszytu, a chwyt ten sam
    static readonly Transform3D LeftExam = HandModel.Frame(new Vector3(-2.655f, 0.769f, 3.60f), new Vector3(0.37f, -0.10f, -0.92f), new Vector3(0.92f, 0.10f, 0.37f), -1f);
    // Długopis: -Y to wkład. Dłoń prowadzi się po końcu wkładu, więc wystarczy powiedzieć, gdzie ma pisać.
    static readonly Vector3 NibInHand = new(-0.0385f, -0.050f, -0.100f), PenAxis = new Vector3(-0.02f, 0.56f, 0.83f).Normalized();
    static readonly Transform3D PenInHand = DeviceFrame(NibInHand + PenAxis * 0.071f, PenAxis, Vector3.Back);
    static readonly Basis PenGrip = HandModel.Frame(Vector3.Zero, new Vector3(-0.60f, -0.13f, -0.79f), new Vector3(-0.74f, 0.33f, 0.50f), 1f).Basis;
    static readonly Vector3 NibRest = new(-2.335f, DeskY + 0.0030f, 3.585f);
    static readonly Transform3D PenOnDesk = DeviceFrame(new Vector3(-2.297f, DeskY + 0.0048f, 3.600f), new Vector3(0.62f, 0f, 0.785f), Vector3.Up);   // tuż pod dłonią, w tę samą stronę
    static readonly Vector3 PenAside = new(0.16f, 0.012f, 0f);            // prawa ręka robi miejsce machającej kartce
    static readonly Color PenInk = new("1d3fa8");

    // ---------- stan obrazu egzaminu ----------
    const float GlanceTime = 0.95f;      // po złapaniu najpierw widać i telefon, i prowadzącego, dopiero potem samą twarz
    const float WritePitch = -17f, WriteYaw = 30f;
    Spring _phoneCam, _phoneHand, _startle, _write;
    float _deskVis, _markHold;
    Vector3 _nib = NibRest;
    (int at, int ink, int marks) _sheetShown;
    bool _sheetDirty = true, _sheetUp;
    Transform3D _mouthLow = Transform3D.Identity;   // prawa dłoń z DeviceLow

    // ---------- upadek telefonu (vape spada osobno: StartDrop) ----------
    int _phoneDrop;                      // 0 = w ręce, 1 = leci, 2 = leży
    float _phoneDropT, _phoneDropHit;
    Vector3 _phoneDropPos, _phoneDropVel;
    Quaternion _phoneDropFrom = Quaternion.Identity, _phoneDropTo = Quaternion.Identity;

    PhoneModel _phoneModel = null!;
    LivePanel _sheetPage = null!;
    Node3D _sheet = null!, _pen = null!, _examPen = null!;

    void BuildExam()
    {
        _phoneModel = new PhoneModel(_body);
        _mouthLow = DeviceLow * DeviceInHand.AffineInverse();

        _sheet = MeshKit.Pivot(this, Vector3.Zero, "Arkusz");
        _sheet.Transform = SheetRest;
        MeshKit.Box(_sheet, new Vector3(SheetW, 0.0010f, SheetL), Palette.Paper, Vector3.Zero);
        MeshKit.Box(_sheet, new Vector3(SheetW, 0.0006f, SheetL), Palette.Paper.Darkened(0.06f), new Vector3(0.004f, -0.0009f, 0.003f), new Vector3(0f, -2.5f, 0f));
        _sheetPage = new LivePanel(_sheet, new Vector2I(SheetPw, SheetPh), new Vector2(SheetW, SheetL), true, DrawSheet, "Strona");
        _sheetPage.Face.Position = new Vector3(0f, 0.0010f, 0f);
        _sheetPage.Face.RotationDegrees = new Vector3(-90f, 0f, 0f);   // góra kartki ku tablicy

        _examPen = PenModel(this, "DlugopisEgzamin");
        _sheet.Visible = _examPen.Visible = false;
    }

    /// Długopis: +Y to skuwka, wkład kończy się na y = -0.071.
    static Node3D PenModel(Node3D parent, string name)
    {
        var pen = MeshKit.Pivot(parent, Vector3.Zero, name);
        MeshKit.Cyl(pen, 0.0042f, 0.0042f, 0.110f, Palette.Clothes[1], Vector3.Zero, null, 12);
        MeshKit.Cyl(pen, 0.0010f, 0.0040f, 0.016f, Palette.MetalLight, new Vector3(0f, -0.063f, 0f), new Vector3(180f, 0f, 0f), 12);
        MeshKit.Cyl(pen, 0.0046f, 0.0046f, 0.036f, Palette.Ink, new Vector3(0f, 0.050f, 0f), null, 12);
        MeshKit.Box(pen, new Vector3(0.0016f, 0.030f, 0.0030f), Palette.MetalLight, new Vector3(0f, 0.052f, -0.0055f));
        return pen;
    }

    void ResetExam(bool exam)
    {
        _phone = 0f;
        _wantPhone = false;
        _catchVape = true;
        _catchPhone = false;
        _phoneDrop = 0;
        _phoneDropT = 0f;
        _phoneCam.Set(0f); _phoneHand.Set(0f); _startle.Set(0f); _write.Set(0f);
        _deskVis = _markHold = 0f;
        _nib = NibRest;
        _sheetDirty = true;
        _sheetUp = false;
        _sheet.Transform = SheetRest;
        _left.Flat = 0f;
        _phoneModel.Reset();
        _examPen.Transform = PenOnDesk;
        _sheet.Visible = _examPen.Visible = exam;
        _note.Visible = _pen.Visible = !exam;
        if (exam) UpdateSheet();
    }

    // ===================== kamera =====================

    /// Sprężyny obrazu. Idą za decyzją gracza, nie za paskiem _phone, więc są na miejscu, zanim mechanika powie "widać".
    void StepExam(float dt)
    {
        bool caught = _phase == GamePhase.Caught && _catchPhone, up = _wantPhone;
        _phoneCam.Step(up ? 1f : 0f, up ? 17f : 25f, up ? 0.85f : 0.95f, dt);
        _phoneHand.Step(up || caught ? 1f : 0f, up || caught ? 20f : 26f, up || caught ? 0.78f : 0.95f, dt);
        _startle.Step(caught ? 1f : 0f, 21f, 0.7f, dt);

        bool writing = _phase == GamePhase.Playing && G.X.Writing > 0f;
        _markHold = writing ? 0.2f : Mathf.Max(0f, _markHold - dt);     // ręka i wzrok zostają chwilę na gotowym krzyżyku
        if (writing) _nib = NibAt(G.X.At, G.X.Pending, G.X.Writing);
        bool desk = writing || _markHold > 0f && !_wantPhone && !G.In.Fan && _phase == GamePhase.Playing;
        _write.Step(desk ? 1f : 0f, desk ? 38f : 15f, 0.9f, dt);
        _deskVis = MeshKit.Damp(_deskVis, desk ? 1f : 0f, desk ? 11f : 8f, dt);
    }

    /// Nakłada na zwykłą pozę pochylenie nad kartką i zerknięcie pod ławkę. _yaw i _pitch zostają nietknięte.
    CamPose ExamPose(CamPose pose)
    {
        if (_deskVis > 0.001f)
        {
            pose.Pitch = Mathf.Lerp(pose.Pitch, Mathf.Min(pose.Pitch, WritePitch), _deskVis);
            pose.Yaw = Mathf.Lerp(pose.Yaw, Mathf.Clamp(pose.Yaw, -WriteYaw, WriteYaw), _deskVis);
            pose.Pos += new Vector3(0f, -0.03f, 0.03f) * _deskVis;
        }
        if (Mathf.Abs(_phoneCam.X) < 0.001f) return pose;
        var lap = new CamPose
        {
            Pos = PhoneEye + new Vector3(0.002f * Mathf.Sin(_time * 0.6f), 0.0015f * Mathf.Sin(_breathPh), 0f),
            Yaw = 0.25f * Mathf.Sin(_time * 0.7f), Pitch = PhonePitch + 0.2f * Mathf.Sin(_breathPh - 0.6f), Roll = 0f, Fov = PhoneFov,
        };
        return Blend(pose, lap, _phoneCam.X);
    }

    /// 0..1: jak bardzo głowa jest schylona nad telefonem.
    float Bow => G.X.On ? Mathf.Clamp(_phoneCam.X, 0f, 1f) : 0f;

    /// Barki nie schodzą razem z głową.
    Vector3 ExamShoulder => new(0f, PhoneSink * Bow, 0f);

    // ===================== telefon i lewa ręka =====================

    /// Telefon nad kolanami. Im goręcej, tym bardziej drży.
    Transform3D LapPhone()
    {
        var p = PhoneLap;
        float t = _time, shake = 0.0007f * _stress;
        p.Origin += new Vector3(0.0012f * Mathf.Sin(t * 0.9f) + shake * Mathf.Sin(t * 31f), 0.0010f * Mathf.Sin(t * 1.4f + 1f) + shake * Mathf.Sin(t * 37f + 1f), 0f);
        return p;
    }

    /// Lewa ręka: z ławki pod blat, a po złapaniu w górę razem z telefonem.
    Transform3D PhoneHand(Transform3D rest)
    {
        float x = _phoneHand.X;
        if (Mathf.Abs(x) < 0.001f) return rest;
        var phone = Mix(LapPhone(), _camT * PhoneStartle, _startle.X);
        return Arc(rest, phone * HandOnPhone, PhoneArc, x > 1f ? 1f + (x - 1f) * 0.4f : x);
    }

    void UpdatePhone(float dt)
    {
        _left.Flat = _phoneDrop > 0 ? 0f : 0.8f * Smooth(_phoneHand.X);
        if (_phoneDrop == 0)
        {
            float x = _phoneHand.X;
            bool vis = x > 0.04f;
            if (_phoneModel.Root.Visible != vis) _phoneModel.Root.Visible = vis;
            if (vis) _phoneModel.Root.Transform = Mix(PhoneStash, _left.Root.Transform * PhoneInHand, Smooth((x - 0.10f) / 0.45f));
            if (_phase == GamePhase.Caught && _catchPhone && _phaseT > 0.18f) StartPhoneDrop();
        }
        else UpdatePhoneDrop(dt);
        _phoneModel.Tick(dt);
    }

    const float PhoneFloor = DeskY + 0.0030f + PhoneModel.Thick * 0.5f;   // leży na arkuszu

    void StartPhoneDrop()
    {
        _phoneDrop = 1;
        _phoneDropT = 0f;
        _phoneModel.Root.Visible = true;
        var from = _phoneModel.Root.Transform;
        _phoneDropPos = from.Origin;
        _phoneDropFrom = from.Basis.GetRotationQuaternion().Normalized();
        _phoneDropTo = DeviceFrame(Vector3.Zero, new Vector3(-0.30f, 0f, -0.95f), Vector3.Up).Basis.GetRotationQuaternion().Normalized();   // ekranem do góry

        const float g = 9.8f, up = 0.9f;
        _phoneDropPos.Y = Mathf.Max(_phoneDropPos.Y, PhoneFloor + 0.05f);
        float h = _phoneDropPos.Y - PhoneFloor;
        _phoneDropHit = (up + Mathf.Sqrt(up * up + 2f * g * h)) / g;
        var target = new Vector3(-2.42f, 0f, 3.43f);
        _phoneDropVel = new Vector3((target.X - _phoneDropPos.X) / _phoneDropHit, up, (target.Z - _phoneDropPos.Z) / _phoneDropHit);
    }

    void UpdatePhoneDrop(float dt)
    {
        _phoneDropT += dt;
        if (_phoneDrop == 1)
        {
            _phoneDropVel.Y -= 9.8f * dt;
            _phoneDropPos += _phoneDropVel * dt;
            if (_phoneDropPos.Y <= PhoneFloor && _phoneDropVel.Y < 0f)
            {
                _phoneDropPos.Y = PhoneFloor;
                _phoneDropVel = new Vector3(_phoneDropVel.X * 0.10f, -_phoneDropVel.Y * 0.28f, _phoneDropVel.Z * 0.10f);
                if (_phoneDropVel.Y < 0.25f) _phoneDrop = 2;
            }
        }
        float k = Mathf.Clamp(_phoneDropT / _phoneDropHit, 0f, 1f), after = Mathf.Max(0f, _phoneDropT - _phoneDropHit);
        // Salto przez krótszą krawędź, a po uderzeniu gasnące klepanie o blat.
        var q = _phoneDropFrom.Slerp(_phoneDropTo, k).Normalized() * new Quaternion(Vector3.Right, Mathf.Tau * (1f - k));
        q *= new Quaternion(Vector3.Up, k < 1f ? 0f : 0.12f * Mathf.Exp(-9f * after) * Mathf.Sin(40f * after));
        _phoneModel.Root.Transform = new Transform3D(new Basis(q.Normalized()), _phoneDropPos);
    }

    // ===================== arkusz i prawa ręka =====================

    static Vector2 Cell(int row, int mark) => new(150f + 36f * (mark - 1), 103f + 30f * row);

    static Vector3 OnSheet(Vector2 px, float lift = 0f)
        => SheetRest * new Vector3((px.X / SheetPw - 0.5f) * SheetW, 0.0012f + lift, (px.Y / SheetPh - 0.5f) * SheetL);

    // Krzyżyk w czasie Writing: dojazd, pierwszy skos, przeniesienie, drugi skos.
    static float Slash1(float w) => Mathf.Clamp((w - 0.18f) / 0.30f, 0f, 1f);
    static float Slash2(float w) => Mathf.Clamp((w - 0.58f) / 0.38f, 0f, 1f);

    /// Gdzie jest koniec wkładu, gdy krzyżyk jest gotowy w części w.
    static Vector3 NibAt(int row, int mark, float w)
    {
        var c = Cell(row, mark);
        Vector2 a = new(-MarkR, -MarkR), b = new(MarkR, MarkR), d = new(MarkR, -MarkR), e = new(-MarkR, MarkR);
        if (w < 0.18f) return OnSheet(c + a, 0.012f * (1f - w / 0.18f));
        if (w < 0.48f) return OnSheet(c + a.Lerp(b, Slash1(w)));
        if (w < 0.58f)
        {
            float t = (w - 0.48f) / 0.10f;
            return OnSheet(c + b.Lerp(d, t), 0.006f * Mathf.Sin(Mathf.Pi * t));
        }
        return OnSheet(c + d.Lerp(e, Slash2(w)));
    }

    /// Prawa dłoń z długopisem: odpoczywa obok kartki albo prowadzi wkład po kratce.
    Transform3D PenHand()
    {
        float w = _write.X;
        var nib = NibRest.Lerp(_nib, w);
        nib.Y += 0.05f * Mathf.Max(0f, w * (1f - w));                                             // przenosi rękę nad kartką
        float nerves = Smooth(Mathf.Sin(_time * 0.7f + 2f) * 2f - 0.6f + 2f * _stress) * (1f - Mathf.Clamp(w, 0f, 1f));
        nib.Y += 0.006f * nerves * Mathf.Max(0f, Mathf.Sin(_time * (10f + 6f * _stress)));      // stuka długopisem
        nib += PenAside * Mathf.Clamp(_fan.X, 0f, 1f);
        return new Transform3D(PenGrip, nib - PenGrip * NibInHand);
    }

    /// Dłoń z urządzeniem przy ustach, w układzie kamery. Nad telefonem schodzi w prawy dolny róg kadru.
    Transform3D MouthGrip()
    {
        float bow = Bow;
        return bow < 0.001f ? RightMouth : Mix(RightMouth, _mouthLow, bow);
    }

    /// Punkt pośredni łuku do ust. Przy schylonej głowie ten z układu kamery wypada pod blatem, więc ręka omija krawędź ławki górą.
    Vector3 RaiseArc() => (_camT * RightArc).Lerp(VapeArc, Bow);

    /// Prawa dłoń: g = 0 trzyma długopis, 1 urządzenie.
    void ExamGrip(float g, float dt)
        => _right.Grip(Mathf.Lerp(0.42f, 0.62f, g), Mathf.Lerp(0.55f, 0.66f, g), Mathf.Lerp(0.72f, 0.75f, g), Mathf.Lerp(0.62f, 0.55f, g), 0f, 22f, dt);

    void UpdatePen()
    {
        // Długopis zostaje na ławce, gdy prawa ręka zajmie się czymś innym. Leży, zanim z rękawa wysunie się urządzenie albo rurka (0.12).
        float away = Mathf.Max(_hand.X, _tubeHand.X) / 0.12f, calm = Mathf.Max(_duck, _askVis) / 0.4f;
        float down = _body.Visible ? Smooth(Mathf.Max(Mathf.Max(away, calm), _surrender.X / 0.25f)) : 1f;
        _examPen.Transform = Mix(_right.Root.Transform * PenInHand, PenOnDesk, down);
    }

    /// Arkusz robi też za wachlarz. Przerysowuje się, gdy doszła kreska albo zmienił się wiersz.
    void UpdateSheet()
    {
        float fan = Mathf.Clamp(_fan.X, 0f, 1.1f);
        if (fan > 0.001f || _sheetUp)
        {
            _sheetUp = fan > 0.001f;
            _sheet.Transform = _sheetUp ? Mix(SheetRest, _camT * FanPose(_fanPh) * SheetInFan, fan) : SheetRest;
        }

        var x = G.X;
        int marks = 0;
        foreach (int m in x.Marks) marks = marks * 5 + m;
        var now = (x.At, (int)(x.Writing * 40f) * 5 + x.Pending, marks);
        if (!_sheetDirty && now == _sheetShown) return;
        _sheetShown = now;
        _sheetDirty = false;
        _sheetPage.Refresh();
    }

    void DrawSheet(CanvasItem ci)
    {
        var x = G.X;
        ci.DrawRect(new Rect2(0f, 0f, SheetPw, SheetPh), UiKit.PaperWhite);
        UiKit.WriteIn(ci, UiKit.PlainBold, "EGZAMIN KOMISYJNY", 18f, 34f, 252f, 24, Palette.Ink);
        ci.DrawLine(new Vector2(18f, 43f), new Vector2(270f, 43f), Palette.Ink, 2f);
        UiKit.Write(ci, UiKit.Plain, "Imię i nazwisko:", 18f, 62f, 14, Palette.Ink);
        UiKit.Write(ci, UiKit.Hand, "ten z tyłu", 132f, 62f, 18, PenInk);
        UiKit.Write(ci, UiKit.PlainBold, "Pytania: patrz tablica.", 18f, 80f, 14, Palette.Ink);

        for (int row = 0; row < ExamState.Count; row++)
        {
            float y = Cell(row, 1).Y;
            if (row == x.At) ci.DrawRect(new Rect2(12f, y - 14f, 264f, 28f), new Color(UiKit.Marker, 0.42f));
            UiKit.Write(ci, UiKit.PlainBold, $"{row + 1}.", 20f, y + 6f, 17, Palette.Ink);
            DrawSmudge(ci, row, y);
            for (int k = 1; k <= 4; k++)
            {
                var c = Cell(row, k);
                string letter = ExamState.Letter(k);
                ci.DrawRect(new Rect2(c.X - 11f, c.Y - 11f, 22f, 22f), UiKit.InkSoft, false, 1.6f);
                UiKit.Write(ci, UiKit.PlainBold, letter, c.X - 0.5f * UiKit.TextWidth(UiKit.PlainBold, letter, 16), c.Y + 6f, 16, UiKit.InkSoft);
            }
            if (x.Marks[row] != 0) DrawMark(ci, row, x.Marks[row], 1f, 1f);
            else if (row == x.At && x.Writing > 0f && x.Pending != 0) DrawMark(ci, row, x.Pending, Slash1(x.Writing), Slash2(x.Writing));
        }
        UiKit.Write(ci, UiKit.Plain, "toner skończył się przed pytaniami", 50f, 401f, 11, new Color(UiKit.InkSoft, 0.75f));
    }

    /// Tu powinno być pytanie. Są dwa rzędy szarych plam, które udają słowa, coraz bledsze ku dołowi strony.
    static void DrawSmudge(CanvasItem ci, int row, float y)
    {
        var c = new Color(UiKit.InkSoft, Mathf.Lerp(0.45f, 0.12f, row / (ExamState.Count - 1f)));
        for (int line = 0; line < 2; line++)
        {
            float x = 50f, end = line == 0 ? 131f : 104f + 22f * UiKit.Hash(row * 5 + 3);
            for (int k = 0; x < end - 4f; k++)
            {
                float w = Mathf.Min(14f + 9f * UiKit.Hash(row * 17 + line * 7 + k), end - x);
                ci.DrawRect(new Rect2(x, y - 8f + 11f * line, w, 5f), c);
                x += w + 4f;
            }
        }
    }

    /// Krzyżyk z dwóch pociągnięć, każde narysowane w części a i b.
    static void DrawMark(CanvasItem ci, int row, int mark, float a, float b)
    {
        var c = Cell(row, mark);
        Vector2 p = c + new Vector2(-MarkR, -MarkR), q = c + new Vector2(MarkR, -MarkR);
        if (a > 0.02f) UiKit.Pen(ci, p, p.Lerp(c + new Vector2(MarkR, MarkR), a), PenInk, 4.2f, row);
        if (b > 0.02f) UiKit.Pen(ci, q, q.Lerp(c + new Vector2(-MarkR, MarkR), b), PenInk, 4.2f, row + 20);
    }
}
