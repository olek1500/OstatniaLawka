using Godot;
using System;

namespace OstatniaLawka;

internal sealed partial class LessonMatch
{
    public bool Rival;
    public readonly float[] HelpTime = new float[Seats], SocialWait = new float[Seats];
    public readonly byte[] Assists = new byte[Seats], Tips = new byte[Seats], Helpers = new byte[Seats];
    public int TipSeat = -1, Informant = -1;
    public float TipTime;
    public int Winner = -1;
    public bool Present(int i) => (uint)i < Seats && Class[i].Active && (!ExamMode || !XFail[i]);

    void SocialStart()
    {
        TipSeat = Informant = Winner = -1;
        TipTime = 0;
        Array.Clear(HelpTime); Array.Clear(SocialWait); Array.Clear(Assists);
        Array.Clear(Tips); Array.Clear(Helpers);
    }

    void SocialAct(int seat, byte code, byte target)
    {
        if (!Present(seat) || !Present(target) || seat == target || SocialWait[seat] > 0) return;
        var p = Class[seat];
        if (code == 120 && !Rival)
        {
            if (HelpTime[target] > 0) return;
            // Przytrzymaj uwagę prowadzącego przy swojej ławce, by pomóc drugiej osobie.
            HelpTime[target] = 5;
            Helpers[target] = (byte)(seat+1);
            SocialWait[seat] = 25;
            Assists[seat]++;
            p.Hot = Math.Max(p.Hot, Linger);
        }
        else if (code == 121 && Rival && TipTime <= 0)
        {
            // Wiadomość tylko dla prowadzącego. Nie zastępuje dowodu.
            TipSeat = target;
            Informant = seat;
            TipTime = 6;
            SocialWait[seat] = 35;
        }
    }

    void SocialStep(float dt)
    {
        for (int i=0;i<Seats;i++)
        {
            SocialWait[i] = Math.Max(0,SocialWait[i]-dt);
            HelpTime[i] = Math.Max(0,HelpTime[i]-dt);
            if (HelpTime[i]<=0 || !Present(i) || (!Rival && !Present(Helpers[i]-1)))
            {
                HelpTime[i]=Helpers[i]=0; continue;
            }
            if (Rival) continue;
            var helper = Class[Helpers[i]-1];
            helper.Hot = Linger;
            if (!ExamMode)
            {
                var p = Class[i];
                float decay = MathF.Exp(-dt*0.76f);
                p.High*=decay; p.Low*=decay;
            }
        }
        if (TipTime>0 && (TipTime-=dt)<=0) TipSeat = Informant = -1;
    }

    void RewardTip(int i)
    {
        if (!Rival || i!=TipSeat || TipTime<=0 || !Present(Informant)) return;
        Tips[Informant]++;
        if (ExamMode) HelpTime[Informant]=8;
        else Class[Informant].Goal=Math.Min(1,Class[Informant].Goal+Gain);
        TipTime=0;
        TipSeat=Informant=-1;
    }

    public void SocialPack(byte[] b,int at,int recipient)
    {
        for(int i=0;i<Seats;i++)
        {
            b[at+i]=(byte)Math.Ceiling(HelpTime[i]*10);
            b[at+4+i]=(byte)Math.Ceiling(SocialWait[i]);
            b[at+8+i]=Assists[i];
            b[at+12+i]=Tips[i];
            b[at+16+i]=Helpers[i];
        }
        if(recipient==Seats) b[at+20]=(byte)(TipSeat+1);
        b[at+21]=(byte)Math.Max(0,Math.Ceiling(TipTime*10));
        b[at+22]=(byte)(Winner+1);
    }

    public void SocialRead(byte[] b,int at)
    {
        for(int i=0;i<Seats;i++)
        {
            HelpTime[i]=b[at+i]/10f;
            SocialWait[i]=b[at+4+i];
            Assists[i]=b[at+8+i]; Tips[i]=b[at+12+i];
            Helpers[i]=b[at+16+i];
        }
        TipSeat=b[at+20]-1; TipTime=b[at+21]/10f; Winner=b[at+22]-1;
    }
}

public partial class OnlineRoom
{
    int _partner=-1;
    void ChooseMate(ClassLink l)
    {
        for(int i=0;i<Seats;i++)
        {
            _partner=(_partner+1)%Seats;
            if(_partner!=l.Seat && l.Match.Present(_partner)) return;
        }
        _partner=-1;
    }

    void SocialKey(ClassLink l,Key key)
    {
        var m=l.Match;
        int i=l.Seat;
        if(!m.Present(i) || m.Over || m.Count<2) return;
        if(key==Key.T || _partner==i || !m.Present(_partner)) ChooseMate(l);
        if(_partner<0) { Note("Nie ma drugiej aktywnej ławki.",2); return; }
        if(key==Key.T) Note($"Ławka {_partner+1}    ·    T zmień    ·    "+(m.Rival?"N donieś":"G pomóż"),3);
        else if(key==(m.Rival ? Key.N : Key.G))
        {
            if(m.SocialWait[i]>0) {Note($"Odczekaj {Mathf.CeilToInt(m.SocialWait[i])} s.",2);return;}
            if(m.Rival ? m.TipTime>0 : m.HelpTime[_partner]>0) {Note("Spróbuj za chwilę.",2);return;}
            l.Act((byte)(m.Rival?121:120),(byte)_partner);
            Note(m.Rival ? $"Wskazujesz prowadzącemu ławkę {_partner+1}." :
                $"Pomagasz ławce {_partner+1}. Przez 5 s można Cię przyłapać!",3);
        }
    }

    void SocialView(ClassLink l,float dt)
    {
        var m=l.Match;
        if(m.Over) return;
        if(l.Teacher)
        {
            if(m.TipSeat>=0 && m.TipTime>0 && !m.Mini)
                Note($"Donos na ławkę {m.TipSeat+1}. Sprawdź dowód!  {m.TipTime:0.0} s",0.3f);
            return;
        }
        int i=l.Seat;
        if(!m.Present(i)) return;
        if(m.HelpTime[i]>0)
        {
            if (m.ExamMode && G.X.At<m.XOpen && !G.X.Done) G.X.Load=Mathf.Min(1,G.X.Load+dt*1.1f);
            Note((m.ExamMode ? "Podpowiedź od grupy" : "Ktoś rozwiewa Twój dym")+$"   ·   {m.HelpTime[i]:0.0} s",0.25f);
        }
    }
}
