using System;
using System.Drawing;
partial class TouMiao {
    Point far=new Point(-500,-500);
    int count;
    void Check(long t,int expected){Check(t,expected,far);}
    void Check(long t,int expected,Point pt){
        int actual=Frame(t,pt);
        if(actual!=expected)throw new Exception("expected "+expected+" actual "+actual+" at "+t);
        count++;
    }
    void Legacy(){
        long t=Now;
        MouseActivity(-25,0,0,0,t);Check(t,42);
        MouseActivity(25,0,0,0,t+80);Check(t+80,44);
        MouseActivity(0,-10,0,0,t+120);Check(t+120,46);
        MouseActivity(0,10,0,0,t+140);Check(t+140,47);
        MouseActivity(0,0,1,0,t+160);Check(t+160,45);
        MouseActivity(0,0,2,0,t+185);Check(t+360,43);
        MouseActivity(0,0,1024,120,t+400);Check(t+400,46);
        MouseActivity(0,0,1024,-120,t+440);Check(t+440,47);
        music=true;MouseActivity(-24,0,0,0,t+800);Check(t+800,48);
        Tap(30,t+810);Check(t+810,25);
        MouseActivity(24,0,0,0,t+865);Check(t+865,50);
        music=false;
        for(int i=0;i<4;i++)MouseActivity(i%2==0?-30:30,0,0,0,t+1500+90*i);
        Check(t+1770,55);Check(t+1980,54);
        dragging=moved=true;Check(t+2000,56+(int)((t+2000)/200%2));
        dragging=moved=false;wave=t+2100;Check(t+2100,30);
        Check(lastInput+18000,58);Check(lastInput+18300,59);
        Check(lastInput+42000,12);
        if(Frame(lastInput+45000,far)>5)throw new Exception("sleep");
    }
    void Verify(){
        long t=Now;
        var foot=new Point(80,171);
        MouseActivity(-12,0,0,0,t);Check(t,60,foot);Check(t+305,62,foot);
        Check(t+601,63,foot);Check(t+800,64,foot);
        Check(t+810,65,far);Check(t+1260,59,far);
        MouseActivity(12,0,0,0,t+1900);Check(t+1900,61,new Point(142,102));
        Check(t+1950,44,far);
        MouseActivity(0,0,1,0,t+2000);Check(t+2000,45,foot);
        MouseActivity(0,0,2,0,t+2030);
        MusicChanged(true,t+3000);Check(t+3000,18+(int)((t+3000)/160%6));
        MusicChanged(false,t+4000);Check(t+4000,66);Check(t+4200,67);Check(t+4420,68);
        Check(t+4630,69);Check(t+5100,70);Check(t+5440,71);
        MusicChanged(true,t+5480);Check(t+5480,18+(int)((t+5480)/160%6));
        MusicChanged(false,t+5590);Activity(t+5620,true);Tap(30,t+5620);Check(t+5620,7);
        t+=5620;
        Check(t+45000,(int)((t+45000)/320%6));
        MouseActivity(1,0,0,0,t+46000);Check(t+46000,72);Check(t+46700,73);
        Check(t+47100,(int)((t+47100)/320%6));
        MouseActivity(9,0,0,0,t+49000);Check(t+49000,72);
        MouseActivity(9,0,0,0,t+49300);Check(t+49300,74);
        Check(t+49700,75);Check(t+50100,76);Check(t+50300,77);
        t+=51000;
        Check(t+45000,(int)((t+45000)/320%6));
        Activity(t+46000,true);Tap(30,t+46000);Check(t+46000,74);
        Console.WriteLine("Passed: "+count+" reaction checks");
    }
    [STAThread]static int Main(){
        try{using(var prev=new TouMiao()){prev.Legacy();Console.WriteLine("Passed: "+(prev.count+1)+" legacy checks");}using(var cat=new TouMiao()){cat.Verify();}return 0;}
        catch(Exception e){Console.WriteLine(e.ToString());return 1;}
    }
}
