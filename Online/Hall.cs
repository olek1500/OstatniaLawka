using Godot;
using System;
using System.Collections.Generic;

namespace OstatniaLawka;

public partial class OnlineRoom
{
    Node3D? _hall;
    Node3D _vent = null!;
    Label3D _slide = null!, _source = null!;
    readonly List<(StudentModel m, Vector3 pos, int seed)> _crowd = new();
    readonly List<Node3D> _hallHid = new();
    float _hallT;
    int _hallFrame;

    void HallBegin(ClassLink link)
    {
        HallRestore();
        var m = link.Match;
        var taken = new List<Vector3>();
        for (int i = 0; i < Seats; i++) if (m.Class[i].Peer != 0) taken.Add(m.Chair(i));
        _game.Students.HallFill(taken.ToArray(), m);
        _hallT = 0f;
        if (!m.Aula) return;
        if (_hall == null) BuildHall();
        _hall!.Visible = true;
        foreach (var c in _crowd) c.m.ResetPose(c.seed);
        // Zachowujemy aktywną tablicę i oświetlenie. Cała architektura i wyposażenie są osobne.
        foreach (var child in _game.Room.GetChildren())
            if (child is Node3D n && n is not Light3D && n.Visible && n.Name != "Tablica")
            {
                _hallHid.Add(n);
                n.Visible = false;
            }
    }

    void HallView(ClassLink link, float dt)
    {
        _game.Students.HallTick(dt);
        if (_hall is not { Visible: true }) return;
        var m = link.Match;
        _hallT += dt;
        _vent.Rotation = new Vector3(0, -0.75f * (m.ExamMode ? 0f : m.WinAmt), 0);
        _source.Text = m.Job == LessonMatch.JobBeam ? "HDMI 1     •     BRAK SYGNAŁU" : "HDMI 1     •     POŁĄCZONO";
        _slide.Text = m.Job == LessonMatch.JobBeam ? "A U L A    M A G N A"
            : m.ExamMode ? $"EGZAMIN     /     {m.XOpen} z 10" : "ANALIZA   MATEMATYCZNA\n∫  x² dx   =   x³ / 3  +  C";
        _hallFrame++;
        for (int i = _hallFrame % 3; i < _crowd.Count; i += 3)
            Students.HallIdle(_crowd[i].m, _crowd[i].seed, _hallT, _crowd[i].pos, dt * 3f);
    }

    void HallClear()
    {
        HallRestore();
        _game.Students.HallOff();
    }

    void HallRestore()
    {
        if (_hall != null) _hall.Visible = false;
        foreach (var n in _hallHid) if (IsInstanceValid(n)) n.Visible = true;
        _hallHid.Clear();
    }

    void BuildHall()
    {
        var root = _hall = MeshKit.Pivot(this, Vector3.Zero, "Aula");
        var b = new ClassroomProps.Batch();
        const float w = 6.65f, end = 9.5f, h = 6.5f, rise = LessonMatch.Rise;
        Color oak = new("bc8555"), walnut = new("74442d"), dark = new("392727"),
            brass = new("e3b468"), red = new("822733"), fabric = new("af3841"),
            ink = new("222932"), plaster = new("e7ddcb"), carpet = new("46414a");
        var light = MeshKit.Mat(new Color("fff3d4"), 0.6f, 0f, 2.8f);
        var glass = MeshKit.Mat(new Color("add4ee"), 0.5f, 0f, 1.35f);
        var rng = new Random(753);
        void Box(float x,float y,float z,float dx,float dy,float dz,Color color) =>
            b.Box(new(dx,dy,dz),color,new(x,y,z));
        void Strip(float x,float y,float z,float dx,float dy,float dz) =>
            b.Box(new(dx,dy,dz),light,new(x,y,z),default,false);
        void Glow(float x,float y,float z,float power,Color tint) =>
            root.AddChild(new OmniLight3D { Position = new(x,y,z), OmniRange = 6.8f,
                LightColor = tint, LightEnergy = power, LightSpecular = 0.14f, ShadowEnabled = false });
        var back = new Vector3(0,180,0);
        // Wysoki strop kasetonowy, drewniane żebra i wpuszczone ciągi świetlne.
        Box(0,-0.09f,2.25f,2*w,0.18f,14.5f,new Color("a68870"));
        Box(0,h+0.12f,2.25f,2*w,0.24f,14.5f,ink);
        for(int i=0;i<9;i++)
        {
            float z=-4.2f+i*1.6f;
            Box(0,h-0.18f,z-0.75f,2*w,0.36f,0.14f,walnut);
            for(int j=-2;j<=2;j++)
            {
                Box(j*2.6f,h-0.06f,z,2.52f,0.1f,1.4f,plaster);
                if(i%2==1) Strip(j*2.6f,h-0.14f,z,2.26f,0.055f,0.18f);
            }
        }
        // Dwa biegi schodów dzielą widownię na trzy sektory. Wysokość pierwszych
        // czterech tarasów odpowiada również pozycjom graczy i nauczyciela.
        for(int row=0; row<7; row++)
        {
            float z=-1.3f+row*1.6f, y=row*rise;
            foreach(var (x,width) in new[]{(-4.18f,4.78f),(0f,1.64f),(4.18f,4.78f)})
            {
                Box(x,y-0.23f,z+0.32f,width,0.46f,1.6f,carpet);
                Box(x,y+0.34f,z-0.23f,width,0.72f,0.095f,walnut);
                Box(x,y+0.32f,z-0.284f,width-0.1f,0.49f,0.022f,oak);
                Box(x,y+0.70f,z,width,0.065f,0.54f,dark);
                Box(x,y+0.745f,z,width+0.025f,0.034f,0.55f,oak);
                Box(x,y+0.614f,z-0.282f,width,0.022f,0.02f,brass);
                for(float a=x-width/2+0.09f;a<x+width/2;a+=0.79f)
                    Box(a,y+0.32f,z-0.306f,0.036f,0.5f,0.025f,walnut);
            }
            foreach(int sign in new[]{-1,1})
            {
                float ax=sign*1.305f;
                for(int step=0;step<3;step++)
                {
                    float top=y+rise*step/3f, sz=z+0.28f+step*0.5333f;
                    Box(ax,top-0.275f,sz,0.97f,0.55f,0.535f,carpet);
                    Box(ax,top,sz-0.25f,0.96f,0.012f,0.04f,brass);
                    Strip(ax+sign*0.34f,top-0.06f,sz-0.27f,0.15f,0.035f,0.015f);
                }
            }
            void Seat(float x,bool extra)
            {
                float seatZ=z+Layout.SeatBehindDesk;
                Box(x,y+0.22f,seatZ,0.14f,0.44f,0.18f,ink);
                Box(x,y+0.42f,seatZ,0.7f,0.11f,0.43f,red);
                Box(x,y+0.69f,seatZ+0.23f,0.72f,0.55f,0.1f,walnut);
                Box(x,y+0.74f,seatZ+0.18f,0.68f,0.48f,0.09f,fabric);
                Box(x,y+0.975f,seatZ+0.21f,0.7f,0.045f,0.12f,red);
                if(!extra)
                {
                    ClassroomProps.OpenNotebook(b,new(x+0.07f,y+0.763f,z),x*3f,ink);
                    ClassroomProps.Pen(b,new(x-0.16f,y+0.765f,z),24f,ink);
                    b.At(Vector3.Zero);
                    return;
                }
                if(rng.Next(3)==0) Box(x,y+0.77f,z,0.29f,0.014f,0.2f,Palette.Paper);
                if(rng.Next(100) >= 48) return;
                var pos = new Vector3(x,y,seatZ);
                var model = new StudentModel { Position=pos };
                root.AddChild(model);
                model.Build(Students.HallLook(rng));
                _crowd.Add((model,pos,200+_crowd.Count*7));
            }
            Seat(0,row>=4);
            foreach(int sign in new[]{-1,1})
                for(int j=0;j<5;j++) Seat(sign*(2.5f+j*0.89f),row>=4 || j>0);
        }

        // Ściany akustyczne i wysokie okna z podziałami.
        foreach(int sign in new[]{-1,1})
        {
            Box(sign*(w+0.1f),h/2,2.25f,0.2f,h,14.55f,walnut);
            for(int i=0;i<7;i++)
            {
                float z=-3.9f+2.06f*i, y=1.1f+i*0.34f;
                float x=sign*(w-0.09f);
                Box(x,h/2,z-0.98f,0.26f,h,0.16f,oak);
                if(sign<0)
                {
                    b.Box(new(0.06f,5.88f-y,1.77f),glass,new(x,(5.88f+y)/2,z),default,false);
                    Box(x+0.07f,y,z,0.22f,0.085f,1.88f,plaster);
                    Box(x+0.07f,4.98f,z,0.1f,0.055f,1.81f,ink);
                    Box(x+0.07f,(5.9f+y)/2,z,0.09f,5.9f-y,0.06f,ink);
                    if (i==4)
                    {
                        _vent=MeshKit.Pivot(root,new Vector3(x+0.16f,y,z+0.86f));
                        var frame=new ClassroomProps.Batch();
                        frame.Box(new(0.045f,4.93f-y,1.66f),MeshKit.Mat(new Color("91b9d1"),0.5f,0f,0.87f),new(0,(4.93f-y)/2,-0.83f));
                        foreach(float zz in new[]{-1.66f,0f})
                            frame.Box(new(0.08f,4.93f-y,0.07f),ink,new(0,(4.93f-y)/2,zz));
                        frame.Box(new(0.06f,4.93f-y,0.045f),ink,new(0.036f,(4.93f-y)/2,-0.83f));
                        frame.Box(new(0.13f,0.045f,0.23f),brass,new(0.09f,0.8f,-1.47f));
                        frame.Flush(_vent);
                    }
                }
                else
                {
                    Box(x,4.54f,z,0.08f,2.4f,1.75f,plaster);
                    for(int n=-5;n<=5;n++) Box(x-0.05f,1.6f,z+n*0.155f,0.08f,3.2f,0.065f,oak);
                    Strip(x-0.1f,4.55f,z,0.11f,1.42f,0.085f);
                }
            }
            Glow(sign*4,4.5f,1f,0.64f,sign<0?new Color("c6deff"):new Color("ffdeb8"));
            Glow(sign*3,5.1f,7f,1.15f,new Color("ffe6bf"));
        }
        // Tylna ściana, dwa wyjścia w osi schodów.
        Box(0,h/2,end+0.1f,2*w,h,0.2f,dark);
        for(int j=-48;j<=48;j++)
            Box(j*0.136f,4.45f,end-0.04f,0.094f,4.04f,0.09f,j%4==0?walnut:oak);
        Box(0,5.68f,end-0.12f,2*w,1.18f,0.12f,ink);
        Strip(0,5.1f,end-0.19f,2*w,0.036f,0.04f);
        ClassroomProps.Text(root,"A U L A    M A G N A",0.48f,brass,new(0,5.67f,end-0.2f),back);
        Box(0,2.28f,9.24f,2*w,0.48f,0.56f,carpet);
        foreach(int sign in new[]{-1,1})
        {
            float x=sign*1.305f;
            Box(x,3.62f,9.33f,1.42f,2.24f,0.11f,ink);
            Box(x,3.58f,9.26f,1.26f,2.12f,0.06f,walnut);
            Box(x,4.06f,9.21f,0.82f,0.58f,0.06f,dark);
            Box(x,3.54f,9.18f,1.14f,0.05f,0.06f,brass);
            Box(x,4.9f,9.25f,0.76f,0.23f,0.1f,new Color("178061"));
            ClassroomProps.Text(root,"WYJŚCIE",0.135f,Colors.White,new(x,4.9f,9.18f),back);
        }
        // Katedra, tablica i ekran nad nią.
        Box(0,h/2,-5.15f,2*w,h,0.25f,dark);
        for(int j=-46;j<=46;j++)
            Box(j*0.143f,3.25f,-5.01f,0.112f,h,0.06f,oak);
        Box(0,1.58f,-4.974f,4.58f,1.46f,0.04f,ink);
        Box(0,0.9f,-4.9f,4.58f,0.04f,0.18f,walnut);
        Box(0,3.85f,-4.89f,5.06f,2.66f,0.12f,ink);
        Box(0,3.85f,-4.81f,4.91f,2.5f,0.045f,new Color("263f5a"));
        Box(0,5.27f,-4.84f,5.28f,0.14f,0.28f,plaster);
        _slide=ClassroomProps.Text(root,"",0.235f,Colors.White,new(0,3.9f,-4.75f),Vector3.Zero);
        _source=ClassroomProps.Text(root,"",0.11f,brass,new(0,3.15f,-4.75f),Vector3.Zero);
        Box(0,3.41f,-4.765f,3.3f,0.018f,0.012f,brass);
        for(int i=-2;i<=2;i++)
            Box(i*0.115f,4.53f,-4.765f,0.065f,0.32f-0.08f*Mathf.Abs(i),0.015f,brass);
        foreach(int sign in new[]{-1,1})
        {
            Box(sign*3.12f,3.79f,-4.83f,0.48f,1.16f,0.31f,ink);
            for(int j=0;j<12;j++) Box(sign*3.12f,3.33f+j*0.084f,-4.66f,0.43f,0.032f,0.03f,dark);
            Strip(sign*3.74f,3.73f,-4.9f,0.07f,4.8f,0.08f);
        }
        Box(5.33f,1.47f,-4f,2.66f,2.94f,2f,walnut);
        Box(5.33f,2.97f,-4f,2.76f,0.09f,2.1f,oak);
        Box(5.33f,1.65f,-2.97f,2.48f,1.39f,0.085f,ink);
        ClassroomProps.Text(root,"A   /   01",0.36f,brass,new(5.33f,1.65f,-2.90f),Vector3.Zero);
        Strip(5.33f,2.51f,-2.97f,2.35f,0.04f,0.05f);
        Box(3.99f,1.12f,-4f,0.1f,2.24f,1.32f,ink);
        Box(3.92f,1.07f,-4f,0.055f,2.14f,1.18f,oak);
        Box(3.88f,1.52f,-4f,0.04f,0.55f,0.86f,dark);
        Box(3.84f,0.98f,-3.58f,0.11f,0.045f,0.21f,brass);
        Box(2.7f,0.36f,-3.3f,1.47f,0.72f,0.68f,walnut);
        Box(2.7f,0.73f,-3.3f,1.57f,0.06f,0.78f,oak);
        for(int i=-7;i<=7;i++) Box(2.7f+0.09f*i,0.38f,-2.945f,0.05f,0.59f,0.035f,oak);
        b.Tube(new(3.18f,0.76f,-3.2f),new(3.18f,1.19f,-3.31f),0.015f,ink);
        b.Tube(new(3.18f,1.19f,-3.31f),new(3.18f,1.21f,-3.42f),0.03f,ink);
        Box(0,5.25f,0,0.08f,2.2f,0.08f,ink);
        Box(0,4.12f,0,0.63f,0.19f,0.48f,plaster);
        b.Flush(root);
    }
}
