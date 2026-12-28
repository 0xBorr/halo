# rows.txt (test "set-rows") -> SetRows.cs. Only text that is written in the source itself, so nothing of this PC gets in.
import sys,glob,os
src_dir=os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))),'src')
src=''.join(open(f,encoding='utf-8-sig').read() for f in glob.glob(os.path.join(src_dir,'*.cs')) if 'SetRows' not in f and 'Test' not in f)
news=open(os.path.join(src_dir,'Changes.cs'),encoding='utf-8-sig').read()   # what is new is no setting
def lit(t): return '"'+t.replace('\\','\\\\').replace('"','\\"').replace('\u2019','\\u2019').replace('\u2026','\\u2026')+'"'
out=[];bad=[]
for l in open(sys.argv[1],encoding='utf-8-sig').read().splitlines():
    p=l.split('|')
    if l.startswith('!') or len(p)!=3: bad.append(l); continue
    if lit(p[1]) not in src or p[1] in ('More',) or lit(p[1]) in news or p[0]=='home' or l.startswith('look|Border around games'): continue
    s=p[2] if p[2] and lit(p[2]) in src else ''
    if not any(o[:2]==p[:2] for o in out): out.append([p[0],p[1],s])
open(os.path.join(src_dir,'SetRows.cs'),'w',encoding='utf-8-sig').write('namespace Halo\n{\n    // Made by work-in-progress\\rows.py: page|row|explanation. Do not edit by hand.\n    static class SetRows\n    {\n        public static readonly string[] All = {\n'+',\n'.join('            '+lit('|'.join(o)) for o in out)+' };\n    }\n}\n')
print(len(out),'rows',bad[:5])
