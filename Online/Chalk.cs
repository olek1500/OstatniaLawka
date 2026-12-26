using Godot;
using System;
using System.Collections.Generic;

namespace OstatniaLawka;

public partial class OnlineRoom
{
    // Kolejne pary cyfr opisują punkty na siatce litery. Spacja oznacza podniesienie kredy.
    static readonly Dictionary<char,string> Glyphs = new()
    {
        ['0']="103041453616050110", ['1']="022026 0646", ['2']="0110304142050646",
        ['3']="00304142234344351606", ['4']="300444 3136", ['5']="40000323334445361605",
        ['6']="4002031323434536160503", ['7']="004016", ['8']="1030414233130100 133344453616050413",
        ['9']="4333130100103041453616", ['x']="0246 4206", ['y']="0246 4208",
        ['+']="0343 2125", ['-']="0343", ['=']="0242 0444", ['(']="20111526",
        [')']="20313526", ['²']="01102021120222", ['·']="2324", ['/']="4006"
    };
    readonly record struct Stroke(Vector2 A, Vector2 B, float Start, float Length);
    readonly List<Stroke> _path = new();
    float _pathLength, _written, _painted;
    int _segment;
    MeshInstance3D? _sheet;
    ImmediateMesh? _ink;
    Vector3 _chalkPoint;
    bool _guide;

    void ChalkBegin(byte seed, bool exam)
    {
        _path.Clear();
        _pathLength = _written = 0;
        _painted = -1;
        _segment = 0;
        int n = 2 + seed % 7, k = 1 + (seed / 7) % 8;
        string[] lines = exam
            ? new[] { $"x + {k} = {k+n}", $"{n}x - {n*k} = 0", $"x² = {n*n}" }
            : new[] { $"y = {n}x + {k}", $"y = {n}·2 + {k} = {2*n+k}", $"(x + {n})² = x² + {2*n}x + {n*n}" };
        for(int i=0;i<lines.Length;i++)
        {
            float x=-1.87f;
            foreach(char c in lines[i])
            {
                if(c==' ') { x+=0.073f; continue; }
                foreach(var run in Glyphs[c].Split(' '))
                {
                    Vector2 At(int j) => new(x + (run[j]-'0')*0.033f,0.34f-i*0.32f-(run[j+1]-'0')*0.034f);
                    for(int j=2;j<run.Length;j+=2)
                    {
                        var a=At(j-2); var b=At(j);
                        _path.Add(new Stroke(a,b,_pathLength,a.DistanceTo(b)));
                        _pathLength+=a.DistanceTo(b);
                    }
                }
                x+= c=='²' ? 0.12f : 0.185f;
            }
        }
        _ink = new ImmediateMesh();
        _sheet = new MeshInstance3D { Mesh = _ink, Position = Layout.BoardCenter + Vector3.Back*0.012f,
            MaterialOverride = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                VertexColorUseAsAlbedo = true, CullMode = BaseMaterial3D.CullModeEnum.Disabled },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        AddChild(_sheet);
        ChalkView(0,false);
    }

    void ChalkClear()
    {
        _sheet?.QueueFree();
        _sheet=null;
        _ink=null;
    }

    void TraceMouse(LessonMatch m,Vector2 look,float dt)
    {
        if (!_held || m.Busy || m.Empty || _tPos.Y > -4.06f || Mathf.Abs(_tYaw)>0.25f || look.LengthSquared()<0.25f) return;
        var stroke=_path[_segment];
        var dir=(stroke.B-stroke.A).Normalized();
        var motion=new Vector2(look.X,-look.Y);
        float along=motion.Dot(dir);
        if(along < 0.52f*motion.Length()) return;
        float rate = m.Bonus>0 ? 2f : 1f;
        float amount=Mathf.Min(dt*1.65f*rate, along*0.018f*rate);
        float end=(stroke.Start+stroke.Length)/_pathLength*LessonMatch.BoardSeconds;
        _written=Mathf.Min(Mathf.Min(m.BoardLimit,end),Mathf.Min(m.Board+1.5f,_written+amount));
    }

    void ChalkView(float progress,bool guide)
    {
        if (_ink==null || _sheet==null || (progress==_painted && guide==_guide)) return;
        _painted=progress;
        _guide=guide;
        float at=progress/LessonMatch.BoardSeconds*_pathLength;
        _segment=0;
        while(_segment<_path.Count-1 && at+0.00001f>=_path[_segment+1].Start) _segment++;
        var curr=_path[_segment];
        Vector2 cursor=curr.A.Lerp(curr.B,Mathf.Clamp((at-curr.Start)/curr.Length,0,1));
        _chalkPoint=_sheet.Position+new Vector3(cursor.X,cursor.Y,0.004f);
        _ink.ClearSurfaces();
        if (!guide && at==0) return;
        _ink.SurfaceBegin(Mesh.PrimitiveType.Triangles);
        void Line(Vector2 a,Vector2 b,Color color,float width,float z)
        {
            var n=(b-a).Normalized().Orthogonal()*width;
            void V(Vector2 v) { _ink.SurfaceSetColor(color); _ink.SurfaceAddVertex(new Vector3(v.X,v.Y,z)); }
            V(a-n); V(b-n); V(b+n); V(a-n); V(b+n); V(a+n);
        }
        for(int i=0;i<_path.Count;i++)
        {
            var s=_path[i];
            if (i<_segment) Line(s.A,s.B,Palette.Chalk,0.006f,0);
            else if(guide) Line(s.A,s.B,new Color("78948a"),0.004f,0);
        }
        Line(curr.A,cursor,Palette.Chalk,0.006f,0.001f);
        if(guide)
        {
            var d=(curr.B-curr.A).Normalized();
            Color yellow=new("ffd465");
            Line(cursor,curr.B,yellow,0.006f,0.002f);
            foreach(int side in new[]{-1,1})
                Line(curr.B,curr.B-d*0.024f+d.Orthogonal()*side*0.014f,yellow,0.004f,0.003f);
        }
        _ink.SurfaceEnd();
    }
}
