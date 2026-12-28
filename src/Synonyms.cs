using System; using System.Collections.Generic; using System.Linq;
namespace Halo
{
    // Other words for the same thing, in English and Dutch: somebody who types "background" means the wallpaper. Every line is one thing.
    static class Synonyms
    {
        const string Lines = @"wallpaper,background,achtergrond,bureaubladachtergrond,desktop picture,behang
theme,themes,thema,colour,color,kleur,kleuren,skin,appearance,uiterlijk,look,style,stijl
dark mode,night mode,donkere modus,black,zwart,donker
night light,blue light,blauw licht,nachtlicht,eye comfort,warm screen
brightness,helderheid,dim,dimmen,lichter,donkerder
resolution,resolutie,screen size,pixels,schermresolutie
refresh rate,hz,hertz,fps,verversingssnelheid,144hz,165hz
display,monitor,screen,beeldscherm,scherm,second screen,tweede scherm
arrange,move,rearrange,position,indelen,verplaatsen,verslepen,positie,layout,volgorde
top bar,topbar,bar,menu bar,status bar,bovenbalk,balk,topdock
dock,taskbar,taakbalk,app bar,launcher,onderbalk
sound,audio,volume,geluid,speaker,speakers,luidspreker,headphones,koptelefoon,headset,output
microphone,mic,microfoon,input,opname
keyboard sounds,key sound,typing sound,toetsgeluid,toetsgeluiden,mechanical
halo sounds,sound effects,effects,geluidseffecten,interface sounds,system sounds,systeemgeluiden
notifications,notification,meldingen,melding,alerts,popups,pop ups,toast,banner
do not disturb,dnd,focus,niet storen,stil,silent,mute notifications
network,internet,wifi,wi fi,wireless,netwerk,verbinding,connection,ethernet,lan
bluetooth,pair,koppelen,wireless devices,controller,draadloos
mouse,muis,cursor,pointer,aanwijzer,dpi,sensitivity,gevoeligheid
keyboard,toetsenbord,keys,toetsen,typen,typing
shortcuts,hotkeys,sneltoetsen,key binds,keybinds,shortcut
power,energy,energie,battery,stroom,accu
power mode,performance mode,power plan,energy saver,energiebesparing,besparing,snel,balanced,quiet,stille modus
sleep,standby,slaapstand,slaap,hibernate
performance,faster,speed up,optimize,optimise,boost,sneller,prestaties,fps boost,lag,slow,traag
storage,disk,drive,ssd,hard drive,opslag,schijf,ruimte,space
free up space,clean,cleanup,clean up,opruimen,junk,temp files,cache,onnodige bestanden,schoonmaken
uninstall,remove,delete app,verwijderen,deinstalleren,apps verwijderen,remove apps
install,download,get apps,installeren,apps installeren,app store,store,winkel
startup apps,autostart,startup,opstarten,boot apps,start with windows,start at login
update,updates,upgrade,patch,bijwerken,windows update
language,taal,region,regio
time,clock,date,tijd,klok,datum,time zone,tijdzone
account,user,profile,profiel,gebruiker,name,naam,avatar,profile picture,profielfoto
password,pin,wachtwoord,sign in,login,log in,inloggen,aanmelden,pincode
lock screen,lockscreen,login screen,sign in screen,inlogscherm,vergrendelscherm,vergrendelingsscherm,welcome screen
privacy,permissions,toestemming,machtigingen,tracking,camera,location,locatie
security,antivirus,virus,defender,firewall,beveiliging
animations,animation,motion,effects speed,animaties,beweging,transitions,overgangen
transparency,glass,blur,opacity,doorzichtig,glas,acrylic,see through
border,borders,outline,lines around apps,rand,randen,lijn,omlijning
rounded corners,corners,hoeken,afgeronde hoeken,ronde hoeken
font,fonts,lettertype,lettertypen,typeface
text size,font size,bigger text,tekstgrootte,groter,zoom,scale,schaal,larger
tiling,snap,split screen,window layout,vensters,naast elkaar,tegels,grid
gap,gaps,spacing,tussenruimte,ruimte tussen
workspaces,virtual desktops,werkruimtes,bureaubladen,spaces,desktops
game mode,gaming,games,spelmodus,spellen
recording,capture,clips,opnemen,schermopname,record
weather,weer,forecast,city,stad,temperatuur
music,muziek,spotify,song,liedje,media
printer,printers,scanner,afdrukken,print
about,pc info,specs,specifications,system info,hardware,over,systeeminfo,versie,version
guide,help,uitleg,manual,tutorial,handleiding,how to,tour,rondleiding
reset,factory reset,restore,herstellen,terugzetten,opnieuw beginnen
terminal,cmd,command prompt,powershell,console,opdrachtprompt
default apps,standaard apps,open with,openen met,default browser,standaardbrowser
magnifier,zoom in,vergrootglas,loep
subtitles,captions,ondertiteling,live captions";
        static readonly HashSet<string> small = new HashSet<string>("a an the my your of to in on for and or is are how do does i can where what change set setting settings turn make find open want de het een mijn van naar op voor en of is hoe waar wat kan ik verander veranderen aanpassen instellen instelling instellingen wil zet zoek switch off disable enable show uitzetten aanzetten uit aan uitschakelen inschakelen".Split(' '));
        static readonly string[][] groups = Lines.Split('\n').Select(l => l.Trim().Split(',').Select(StartFind.Fold).Where(x => x != "").Distinct().ToArray()).ToArray();
        // What means the same as these words (already folded, without the little words), and how sure that is.
        public static List<KeyValuePair<string, double>> Like(string core)
        {
            var d = new Dictionary<string, double>(); if (core.Length < 2) return d.ToList();
            foreach (string[] g in groups)
            {
                double k = 0; foreach (string t in g) k = Math.Max(k, t == core ? 1 : t.Length >= 3 && SetSearch.Inside(core, t) ? 0.72 + 0.2 * t.Length / core.Length : core.Length >= 4 && t.StartsWith(core, StringComparison.Ordinal) ? 0.6 + 0.3 * core.Length / t.Length : 0); if (k == 0) continue;
                foreach (string t in g) { double was; if (t != core && (!d.TryGetValue(t, out was) || was < k)) d[t] = k; }
            }
            bool sure = d.Values.Any(k => k == 1); return d.Where(x => !sure || x.Value == 1).ToList();   // the words themselves stand in a line: then a part of them says nothing
        }
        // Single words that mean the same as this one.
        public static HashSet<string> Twins(string word) { return new HashSet<string>(groups.Where(g => g.Contains(word)).SelectMany(g => g).Where(t => t != word && t.IndexOf(' ') < 0)); }
        public static string[] Core(string q) { var w = q.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries); var c = w.Where(x => !small.Contains(x)).ToArray(); return c.Length > 0 ? c : w; }
    }
}
