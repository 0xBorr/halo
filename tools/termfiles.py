# terminal/own/*.ps1 and terminal/halo.png -> src/TermFiles.cs, so that Halo.exe carries its own terminal. Run after changing one of them: python tools/termfiles.py
import base64,os
root=os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
def text(n):
    t=open(os.path.join(root,'terminal','own',n),encoding='ascii').read().replace('\r\n','\n')
    return '@"'+t.replace('"','""')+'"'
png=base64.b64encode(open(os.path.join(root,'terminal','halo.png'),'rb').read()).decode()
s='namespace Halo\n{\n    // Made by tools/termfiles.py from terminal/own and terminal/halo.png. Do not edit by hand.\n    static class TermFiles\n    {\n        public const string Icon = "'+png+'";\n        public const string Start = '+text('start.ps1')+';\n        public const string Banner = '+text('banner.ps1')+';\n        // The command prompt: name, then text.\n        public static readonly string[] Cmd = {'+','.join('"'+n+'",'+text(os.path.join('cmd',n)) for n in sorted(os.listdir(os.path.join(root,'terminal','own','cmd'))))+'};\n    }\n}\n'
open(os.path.join(root,'src','TermFiles.cs'),'w',encoding='ascii',newline='\n').write(s); print(len(s),'bytes')
