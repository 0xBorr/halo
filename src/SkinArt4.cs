using System; using System.Collections.Generic;
namespace Halo
{
    // Red Dragon: clear black glass, white words, and red only as a small light. In the lower corner of a panel, faint as a watermark, the head of a Chinese dragon. Its eye glows, and now and then it blinks.
    static partial class SkinArt
    {
        class Piece { public int Kind; public double[] P; }   // Kind: 0 shade, 1 red, 2 lit red, 3 bone, 4 the eye
        const double DragonW = 2000, DragonH = 1125, EyeX = 1036, EyeY = 485; static Piece[] dragon;
        // Drawn for Halo, in points: first the kind of a shape, then two signs for every number.
        internal static int DragonCount { get { return Dragon().Length; } }
        static Piece[] Dragon()
        {
            if (dragon != null) return dragon; var l = new List<Piece>(); Func<char, int> n = c => c > '\\' ? c - 36 : c - 35;
            foreach (string s in Lines.Split(' ')) { if (s.Length < 13) continue; var p = new double[(s.Length - 1) / 2]; for (int i = 0; i < p.Length; i++) p[i] = (n(s[1 + 2 * i]) * 91 + n(s[2 + 2 * i])) / 4.0; l.Add(new Piece { Kind = s[0] - '0', P = p }); } return dragon = l.ToArray();
        }
        // For the checks: every shape is read, stands where it belongs, and there is an eye.
        internal static bool DragonWhole() { int eyes = 0; foreach (Piece q in Dragon()) { if (q.Kind < 0 || q.Kind > 4 || q.P.Length < 6) return false; if (q.Kind == 4) eyes++; for (int i = 0; i < q.P.Length; i++) if (q.P[i] < -1 || q.P[i] > (i % 2 == 0 ? DragonW : DragonH) + 1) return false; } return eyes > 0 && DragonCount > 300; }
        static readonly uint[] dragonInk = { 0x8E141C, 0xC41A22, 0xF2443E, 0xF6E8DE, 0xFFB45A }; static readonly double[] dragonA = { 0.105, 0.13, 0.165, 0.105, 0 };
        // Where the head lies in a panel, and how large. False: this one is too small or too flat for it.
        static bool Lair(SkinPen p, out double x, out double y, out double s)
        {
            x = y = s = 0; double w = p.W, h = p.H; if (p.Strip || w < 230 || h < 64) return false; bool low = h < 170; s = low ? h * 1.55 / DragonH : Math.Min(Math.Min(w * 1.12, 620) / DragonW, h * 0.62 / DragonH); x = w - DragonW * s * (low ? 0.70 : 0.88); y = low ? h * 0.5 - EyeY * s - h * 0.05 : h - DragonH * s * 0.93; return true;
        }
        static void DragonStill(SkinPen p)
        {
            double w = p.W, h = p.H, x, y, s; p.All(Hue.Line(0, 0, 0, h, 0, White, 0.035, 0.35, White, 0.0, 1, 0x7A0C14u, p.Strip ? 0.04 : 0.10)); if (!Lair(p, out x, out y, out s)) return;
            double r = 760 * s; p.All(Hue.Round(x + EyeX * s, y + 560 * s, r, 0, 0xB0121Cu, 0.13, 0.55, 0x8E101Au, 0.05, 1, 0x8E101Au, 0)); foreach (Piece q in Dragon()) if (q.Kind < 4) p.I.Stamp(q.P, false, x, y, s, s, 0, 0, Hue.One(dragonInk[q.Kind], dragonA[q.Kind] * (h < 170 ? 0.72 : 1)));
        }
        static void DragonDraw(SkinPen p)
        {
            double w = p.W, h = p.H, t = p.T, x, y, s; const uint red = 0xFF4A4E; if (Lair(p, out x, out y, out s))
            {
                double beat = 0.72 + 0.28 * Math.Sin(t * 0.9), k = SkinPen.Mod(t + p.Seed * 2.3, 11), lid = k < 0.34 ? Math.Abs(k - 0.17) / 0.17 : 1, ex = x + EyeX * s, ey = y + EyeY * s, g = 150 * s; p.I.Dot(ex, ey, g, g, Hue.Round(ex, ey, g, 0, 0xFF7A3Cu, 0.34 * beat * lid, 0.4, red, 0.13 * beat * lid, 1, red, 0));
                foreach (Piece q in Dragon()) if (q.Kind == 4) p.I.Stamp(q.P, false, x, y, s, s, 0, 0, Hue.One(dragonInk[4], (h < 170 ? 0.6 : 1) * (0.42 + 0.30 * beat) * lid));
                int n = h < 170 ? 3 : 8; for (int i = 0; i < n; i++) { double u = SkinPen.Mod(t * (0.035 + 0.02 * p.Rnd(i * 5)) + p.Rnd(i * 5 + 1), 1), a = Math.Sin(Math.PI * u) * (0.30 + 0.4 * p.Rnd(i * 5 + 2)), ax = w * (0.35 + 0.65 * p.Rnd(i * 5 + 3)) + 14 * Math.Sin(t * 0.5 + i * 2), ay = h * (1.02 - 0.62 * u), q = 0.7 + 0.8 * p.Rnd(i * 5 + 4); p.I.Dot(ax, ay, q * 3.4, q * 3.4, Hue.Round(ax, ay, q * 3.4, 0, red, 0.5 * a, 1, red, 0)); p.I.Dot(ax, ay, q, q, Hue.One(0xFFB09A, a)); }
            }
            p.Rim(0.7, 1.15, Hue.Line(0, 0, w, h, 0, White, 0.46, 0.35, White, 0.12, 0.72, 0xFF8A86u, 0.14, 1, red, 0.55));
            double far = p.Strip ? 340 : Math.Max(120, w * 0.42), at = SkinPen.Mod(t * 0.045 + p.Seed * 0.31, 1) * (w + 2 * far) - far; p.Rim(0.7, 1.3, Hue.Line(at - far, 0, at + far, 0, 0, red, 0, 0.5, red, p.Strip ? 0.55 : 0.70, 1, red, 0)); p.Shine(0xFFD9D4, 0.85, 105, 1.5);
        }
        const string Lines = "0eH1#eB0}fY/^f704 0c66<c.6<c,62c:5tdh5Of94cg24&h^2ggV3zfj4_eu5;dl5p 0fn8cfh8]fv8Fj96]ll5hn%5On`5Mld5tjE6ei07A 0M-9/M'9)M^8VS?5tT85`Ti5dU#5nTu6,T86$SW60Mr8{M59' 0Z>6eZ&6aYl6N^16$b?6&b?6.a}6H^=6@ 0ok6amN6Bme6<og6X 0g*7-es7" +
            "+ey7%g*7% 0bz7^bl7[d779eH7)ek7+cw7E 0S7:HRu:>SK9xSz9ET}7ATk8(T:99Sf9~ 0G;9'Fc8FF682Eb8*DP8*C588DH7vEY7vF>8*Fw8FG18XG=8q 0fj9hff9`iR7|go9/ 0RJ93RL8}R@8uRD8mRR8cRV8kRc8gRi8mRc8sRP8qRT9) 0CK=KBk=KB(<uB6<oBg=#C#=#CK<wCU<aCY<" +
            "DCA;xBX;?Cl:TF29?Fg8kF}9)G-9bFy:ZF_:uF.;5Ev;9EM;%E);%Do;?Ds;[E1;zEU<6E|<@EI<_ 0Zw9/Zc9/Za9)Zw8s[+8s 0YM9;YE9;YC91YU9#Yx8} 0F:<*Ef<&EK;lEj;vFZ;nG3;UG^;3Gz:_H&::H&9)H,9'H69MH6:>Gz;+G[;MG7;f 0XH9`X>9^X@9OXm97Xw99 0Zg;bZa;[[" +
            "I:k],:,]e9` 0QE;-Pi;-P$:yN@:*O7:LPL:mQQ:mRT:RR2:y 0h/;Mg};KjE:Hj|:> 0dl:ydU:wdp:iek:_ 0Nc<kNH<eNT<XNR<&Op;MP&;SOv;xOK<c 0Mv<cMI<RMC<LMK<8N>;vN8<4N@<L 0Bc>P@}>H@T>8@@=x?h=t?S=h?M=j?Q=v?C>(?3>(>u=n>i=U>u=M>y==?7=+?`=C?x=C@" +
            ",=/@>=n@X>(B.>(C#=lDP=[Ej='F*='G'=?G`=?Gx=3H:<qHJ<LH]<:Hm<>IM<wJT=AJ>=pIj=`Hm<{HX<wH,=CG`=WG/=[Fk=SEz=SDa>0DX>0DD=tC`=tC'>L 0PX=#PP=#PH<oOb<aOx<:Q?<@Q=<NPi<cPZ<q 0SO=7RB<{R@<iRc<cS'<FS|<JTR<DTV<XT@<sT(<oSt=/ 0R:=;Qn=;QA=" +
            "+Q;<}Q^<_Qz<cR,<iR0=-R<=1 0Ti=GT_=ETT=3T4=7T2=-TH=+Ti<gUt<m 0V{=3VJ=3V,<qW#<oWA<y 0No><NR><ND>&NN=SP:=-P(=GOE=rO?>0 0St>HS3><RV>$RH=IR_=;TF>&TD>4T$>, 0Ly=xLg=vLc=^Li=WM-=GMp=EMM=h 0Mj>(MC>&MY=xN.=CN:=CN4=r 0Kl>@KK>@JV>$J" +
            "a=YJs=SLJ=~LD>, 0PT>aOl>aOU=~Oh=pQd=bQh=nQO>.QM><Q->P 0]m>}]Z>w]q>a_6><_o>4aH><co>ee$>ef9>DgP=bf1>Pe4>md#>qaX>L`/>D_*>T 0QY@&Q=?UPu?AN_?ALy>uKz>RL4>LLe>,Lq>,Lu>8MU>8N.>@NB>LOK>LO[>qO|>uPu>mQY>PR(>gQx?O 0Xm?%X_>{Xq>eYG>V " +
            "0](?%[~>{]0>i]R>_ 0Ur?1Uh?#Uv>qV:>aVX>cV.?) 0SdA7S;@{R,?`R:>uRm?CS)?xS)@8 0^-?I]o??^%?-^Q>y^W?#^G?; 0QADkPaD_PTDROGD&M~CULXC5J:BqG`AtDiA'D_@}DZ@]Dc?'E^?9Er?QF.?^F>?^F@?OFN?MH}@2JB@_JuArK7B8KWBLKjBJKjB&KUA9KWA/KdA/LXAKLuA" +
            "`M=A`OhBDQAB]SWBmSfBwSjC+TBCWT4CfRVDF 0]L?Q]@?Q]2?;]P?5 0]X@2]N@0]J?|]m?v]q?U^I?U^W?h^U?v 0UMA'TX@gT6@0T6?pSv?[T0?bV$@qUz@{UU@{ 0bQ@o`[@2^z?r^l?l^l?``??zay@R 0W|A'W7A#VJ@gVH@HVc@>Ve@,VN@&VB@.V8?hVJ?bY?@PXy@gXe@gX<A# 0T$B" +
            ",SCAdQh@HQh@8Qz?vS+A/T*Az 0UzBDT]AWSb@XSx?zT&@$T&@@TH@wU1A7UOA9V$B* 0YQA/XsA%YW@XYY@:ZN@JZu@]Y~A+ 0ZwA7ZJA3ZHA-[5@e[7@:]>@][t@w[`@w[7A3 0XXB<VZAWUxA5V2A+V6@wWGA7XDA3XVAIXNAnX_A~ 0YzB@XyA|XcAbXgA=YbA?YdAYZ$B& 0[dB<Z6AtYtA" +
            "IYtA=ZVAG[?AC[KAW[jAb[jB6 0UrB}TXB(T*AUT<AWT]AtUrB]U|Bk 0^QB]^5BP](BH[zBB[zAz]DAd^9A[^OB2 0_ZBi^hBc^UA[_@A^_HAn_HBF_aB_ 0SWBLSEBBRsA`SUB2 0U^CIT<BLT2BBT6B2TLB8UbC1UhC; 0X}BuX&BJY=BLY;B_ 0U%C^TmC^S|BySnBNSxBLTuC5U+CK 0VwC" +
            "-V>BmV4B_W-B{ 0`SEG_6DJ^YD.]TCrZVCYYfCAY?C+[lCI^ECn_>DB 0V*CQUtCOU~C1VPCG 0]$DR[vDP[vD@](D&]RD,]HDB 0G'G=FaG7F_FXHTFDJ6E|MIDZNVD:O#D2O7D6PgDuPLE'NwE3M~ECJ&FqHeG- 0]uDw]HDs].De^%DB^=DF^ODa 0EYG=C|G-B.FT@@E[?[E/>}DT?+DR?dD" +
            "{@mESBFF0CpFPEbF] 0iiE`gPE5h#E3iDEGieES 0Z*FXZ$FVZ6F@ZXF.ZXEzZ>E|Z*E[Y`EQYvEGZ>E`ZyEvZNFD 0csF]brF]b9FPaDF(`^EQaaF0bEFHbnFPdnFJ 0X<GIWQG?WlFXY)F4Z(F*YnFDXTG) 0UjG^U`GWUrG=W^F>WIG'W'GMV{GEVZGE 0]XG)[MFc[lFX]DFi 0iDKEh/J$f" +
            "nHoe@GncPFockFmdOG1fbHRhMJ2i>K3 0VFHBV,H@VoGzW?GQX0G^X:GtX,H& 0hCGzfjG^fdGSh;Gr 0UUH*UGH$V8GdV2Gn 0S+H&RsH&RqG|S;GfS=Gp 0a]I/a(I#`1GpaDH_ 0RFI'R<I%R<HqR4HmR8H@RcH.RuHe 0TPI+SCI+S1HeStHRT@H>THH.TmH.U5H6UIHRU|HiUzHw 0O;IxN" +
            "ZItNDI9O;HwO|HsP$I#OhI'O^I1O`ICPwIAPiIO 0Q=ICQ/IAQ)I/PNI-Q1H{Q?I- 0b~KIbjKEb-Ju`bI^`xI` 0F{MKFZMKF:M7EKLHD2JgCzJ>C|J4D,JHDTJ]D_JZDeJ<D}JLEfJLEpJVElJkEYJuEAJuE?K#EUK9F:KQG7KbH]KbK3JyN2IhN>IhNDIrNBI|MAJ8LuJTJ&KbHyL*GpLBGUL" +
            "]GUL}GMM1 0b=JHaoI~aeIhb'Inb?J> 0f)LkdKK~c0K+c>K-dWK~ 0dSM'c{L_c,KpcRL& 0e<LgdKLFciKx 0k:N4k(N*j1LwjSM5 1f11xf/1ri8.mk>-#kT,}i</%gN0sfr1;fO1^fI1t 1i@-ti:-rim-;j'-9 1e81'd~0yew0(g$.ggB.Xg<.kfG/t 1bU1;b;19bv0ccD0T 1cJ5tc>5" +
            "tc<5fci4Hc{3Mdl3=f=2mhl1piB1jhv2Jh#3AfQ4Rd|5G 1c{24cc24ca2.cs1|d/1|d12& 1Yz6LYQ6DXy5tXN5%Xa4kYf4:Zo3z]43jca3Sc84<b`5YbE6$^16$ 1h'3~gu3xio3SiD3f 1k.5#jh4yl'4cm&4Dk{4o 1M)9'L{8}Lw8mMn7MN.7MNw71R25`Sd5/S|4{Ta5;U'5YU%5lT85`S" +
            "d5hS#6$M^8V 1fn5+f[5%fb4{gF4{gL5% 1ZZ;bZN;bZ<;O[p9|]P9O^Q9#`[8BaP7rb#7CbK6gc<5)c45MbW6oa{7`aT8&``8R^j9/]a9`],:, 1G/7MFJ71F@6{Ez6aDe6HDR62D*55D853Du5GEU5dF06>FP6{Fw75 1W`5xW#5tVq5AWO5;X(5GX.5MX*5^ 1XD5pX:5nX@5;XV5f 1g&8Bf" +
            "|8<g67ziL6ijr64m45Onj5;oo5?q(5Wr;6&ok5KnE5Km@5[k26<iy6i 1jI5li85lh%5^hh5Siy5Sjh5^ 1eu:(ek9~gF9/ii7Yk66qmL5|nn5`o45bmP6(k>6yim7fg:9G 1T07-T&6wT$6HTq6HU#6BU16(VR5dVi5jVR6DUn68Tq6aTP6a 1t+7)r=7%mc6:n)60r96us.6}t/6yt57# 1YI7" +
            "YXB7KXZ6{XX6TY16TY96LZ$6wY|7+YQ7E 1S+8ZS%8XR}7`Re7#Sl6PSv7O 1^97E^+7C^37+^-6]^=6]^l6w 1]H7b[[7Y[O7Q[37U[)7K[M7+[[6i]X6a^#6{ 1tt6}t`6}t^6wus6g 1>w;^>i;[>P:V>P9Y?Y7??|6i@&6k@*7C@R8T@Z9EA)9lB&9pCK9KE^8>F>8JFa8eFX8yF29?Cl:TB" +
            "R;AAf;1@D;1?[;A?I:g?E:*?3:(?-:>?5:B?5:g?I:g?[;A 1Wd7^W)7WV}77W'6mX46iXF6oXB7' 1ZZ7QZ(7GZ:6y[;6m[A6sZ{7-Zq7C 1b=7jb77dbI7Qd77)ey6qg<6sg27%ey7%d779 1Q%:qP8:iO#:DMr9lM=9GM;9=MQ97NR9hP8:8QA:@Qz:4Rk9pS79SS~8XTk7+Ty7%U'7/T:8uS" +
            "n9USK9xR{:<R6:] 1F:;vEj;vEI;jE';KE';?E=;5Eb;EEr;UF:;YG#;=GA;#GI:_G5:RG=9~G=8qG/8VFR82EY7vDH7vC#8>BB8>B<88C[7bDD7QEj7EE~79FB7AG?7vGf8@H&8uH&::Gz:_G^;3G?;MFo;f 1UQ8VTo8TU/7[V:7EVN79Vg79Vq7OVP8$V28>Uf8.U`8P 1mH82jn7^jd7Sjz7" +
            "Ml`7rm@8& 1Jg8.Je7|J{7UJ}8$ 1]u7z]e7z]Z7l]u7U^%7U^+7p 1Z_9+Z89%ZD8TY`7tYb7nYv7rZ$7lYv7YZN7b[E8T[?8kZw8s 1YA97Y395Y;8iXV8$Y%7~Xy7jY17jYE7vYM8*Y^8.Z08]Z&8sY^8{ 1[d8R[Y8P[A80]08.]08&[n7p[p7j]47r]N8( 1lh8klG8klE8en~8:p786p=8" +
            "<nf8F 1Wh9dW99YW98qW+8ZXP8cY'8uXy93XP9CX89` 1rY97p|8woN8{n^9/n?9)oF8op[8kqa8w 1c2:$b^:$b[9ze:8yd`9K 1_J9x_49^_c9+`'8{`38{`n9Q`l9[`C9[`79h 1V_9pV:9pV89jV_9CW'97W)9M 1ZF9xY`9YYf9SZF9[ZH9MZ89=Z_9? 1Aj>,@X>(@>=n@,=/?x=C?`=C?" +
            "==)@,<gA1<_Az<kBk=KCK=KD$=;EI<_E~<>FR<:G+<*Gh;bHB;#HH9WIS<(Ip<$Ib:yJ0;+JX<(JL<iJN<wJa<}JV=?IM<wHm<>H]<:HJ<LH:<qGx=3G`=?G'=?F*='Ej='DP=[C#=l 1^E:8^9:8]w9r^59`^M9`^z9l_(9v^~:( 1Yb;)Y%:}Y3:_Y3:>X>9rYY9pZ*:(Z<:BY|:w 1[p:}[j:" +
            "{[z:o]*:V]]:(]{:>]u:H]D:] 1W|;1WW;1WA;'Wf:_Wh:,X8:,Y#:NXq:iXP:uXD;) 1e(:idr:ge,:TfK:Bf):X 1Vw;%Vi;#Vm:kW3:LWS:DWU:R 1RZ<gR<<aR<;ORD;'Ro:aS1:wSS;YT<;~TR<4TR<@S|<JS'<F 1Nk;zN];xNq;dNq;SN2;%N6:uNZ:iO+:iOG;-Ov;;Ot;M 1WC<wW#<" +
            "oVR<sTm<gTo<DTc<8Ts<(Ts;lTZ;CT_:sUQ:yVZ;IW);pW5<,WM<]WM<m 1Kh;bK#;bJq;/L<:yL6;/ 1MU<2MK<0MG;|M`;OM`;?ME;5M;;+MA;%M^;%N.;MNX;[NF;r 1R*;jQ5;bQ';SR*;Y 1Lq<JLg<HLe<6L&;dL,;YLe;ULm;bM?;`M3;xM7<8 1Q=<>O|<:Oz<4P@;UPi;bQ5;zQ?<( " +
            "1Xu<cXT<cX,<NW`<RWE;tW|;rX$;jX4;nY7<LY-<Z 1L$<_K+<JK%;xKG;rL$;~LN<D 1R*<gQ`<]Qd<8QO<4QQ;vR,<( 1Z2<oYQ<cYK<<Y'<$Yv<&Zc<6Zi<@Za<P 1e$>eco>e``>4_N>8]y>a]o>Z]y>@__=xa,=|co>Pdh>Te]>Hfz=piJ<$hK<wf~=|em>T 1]L=K]@=K]2=5^9<J^Y<>_" +
            "$<X^v<o^5=# 1ae<w`~<ibp<Pbj<g 1Le=[LZ=YLR=AL*<uL,<oM-<ZM^<sMx=9Mj=CM-=G 1LP>$Jg=SJ}<eK7<_Kl<sLB=QLR=r 1N:=CN,=AN,=)M|<yN*<oNP=- 1NZ=SNP=MNe=9Ne<}Ns<wO`<sP6=%Op=7 1Yn>yYK>sYl>FYl>*YW=nZD=nZD=^Z$=9Yx=)Y~='[%>:Zw>LZN>XZB>m " +
            "1P8=pOp=pOn=jP4=WPT=3Py=3Qd=MQb=` 1Y9=pXs=YXm=3X{==Y#=Q 1[K?5Z_?1ZP>{[->V[9>>[9>*[+=l[l=p[r=j[I=E[K=?[d=?[t=C]6=b]R>6]g>F]T>]]0>i[t?- 1TD>$SC=[R}=ESp=CS|=ST4=ST<=GTH=GTR=f 1Wt?-W^>wWj>.WK=|Vs=tVg=SY-=xYW>2YM>PXq>eX]?%X,?" +
            "% 1JF@_HT@&FB?MF<>FFD=nFJ=hFq=nFy>VG5?;GS?^Gt?bGz?WGv>RH&=fH0=`HX=dHc>.H_?'Hk?`H{?xIA@6IW@4IK>_IW=rJ6>$JH>6J@>> 1Uf?%Tc>>Tc>*TZ=~Tm=dUn>(VX>NVV>aV.>e 1S`?bSG?YRJ>aR2>]Q~>eQW>NQp>2R&=hR:=hRD>2Rg>DSr>ZSn>sSv?# 1YE@NVB?bVT?" +
            "'Vm>oVy>.WU>:WI?+W`?=Xy?5Y'??Y+?lYG@8 1EY?9De?%Dg>JE9>8 1U~@oSz?WT.>wTD>LU%>iUd?GV(?|V4@HV4@X 1S[BqP4BLM5A`M/A)M5?AL@?AL6?KL:@iLVAIK[A/KQ@mKY>gKh>aLi?)PD?zPH@&Oh@*O-?lO'?fN&?fMx?pMx@,N0A-NRAdNkApN}AnNyA)O-?lOh@*Ob@@OvA=P" +
            "&AUPLAtPcAnPc@yPo@0QI@BQK@TR(A-S7BTSbBk 1`l?-_D>g`K>y 1C/@RBy@DBm?pBs>mB}?# 1[#@ZY^@:Y;?[Y7?+Z:?)ZF?=Zg?EZq?[Zu@0[%@@ 1]D@_[7@:[)?|[%?G[t?A].?` 1ePBHdxB0cZA?b9@_`??z^j?^^`?G_w?Yb1@Fd;AOePB@ 1SpA?S)@8S)?xRw?MSM@,SQ@DSI@aS" +
            "vA1 1EbF]CpFPBFF0@mES?'DR>TCt>HBs>eAf?)A5?5A5?EAf?UB{?pCE@yCvBwDJD$DVE%DVFJDFHeCnJ:C)J_C)K?C9L]CIMnCfNyD0MIDZJ6E|H<FHF_FXFaEIFNEGE|Ez 1l/FHk6F,j5EWfYC=f%BuesB_iqE;jYEd 1d;FPbnFPb5FDaDE|_>DB^ECn[lCIYUC-Y9C%Y7BwYIBqZJC%[CC" +
            ")]@C9^QCY_JD.aHEhb%F,bbF@csFHewF2 1aLE?a$E#_TC[`7D* 1WpE|WjEnX2EQX0E?WKESW%EAX}CrY'D(XwDqXZEA 1[[D_[KD_ZFD2Y[D$YzCvZcCv[OD>[bDT 1[tDB[ACx]$C~]&D, 1YfEOYYEOYAE7X{E5Y1DoYtEE 1gkE3gBE3g(E)ggE+ 1X$FTWnFRWrF6XDEtXmEGY1EGYQEhY" +
            "vElZ$EzY~F(Y)F4 1U5GrU'GWU3GGUGFVU7FBU7F*TsErTyEhUbEpV*F,WYF*W^F6WOFDUrG=UYGb 1]8Fe[`FX[YFN[pFD 1S|GzSOGzSUG[SIGSSIG;S/G1S)G'T}FHU/FcT{GCTTGr 1eqG9dzF_e,F] 1j)KniPKMhMJ2g.HseqGzcuFodKFid|F}g*HJhMIf 1R.HoQ?HiPwGWPsG3PyG-Q" +
            "QFuQrG-R.GIS5GSS5GdS'GrR8H@ 1k_IljEHoiDH:h;Grf^GQf;G3h'GUiPH&jfHs 1`xHw`[Ho_HG`_ZGU_sGY 1hGH:g6H&g0Gxh3H. 1PuHoPaHoPHHcOQHaPqH2Q'HaQ%Hk 1UzHcUIHRU;H<UvHR 1H]KbFsK^EUK9EGK/E?JwEjJmEpJVE^JHD}JLDiJ<D]J]D,JHCbI^CfHyD8I;DeIhE" +
            "5IpEIIpF&IWF6IWFgIpF{IpG5IYG9I=GCI;GQIEGEIUGEIfGUJ*GYJJGxJaH4JeI=J]KCJ4N&I3N0I5N:IhK3Jy 1WWJHW9I~W9IrVLI%VNH{W=In 1VBLJU/K'TVJ.TDI[TRI^U3JwVDLD 1c.KIauJT`~Iba,I`a@IpbAJm 1X4NeV_MKU#KtTFK/SUIrSSIdT&InU7KlVRM/X,NT 1h#M7gJM" +
            "3fUL{dWK~bMJTb'Ijb5IhcRJ}e8L2fULog{M/ 1Q%K1PkJ_PeJ0PoJ2 1QrLgPVK;P*JJP,J@PBJRPoKC 1RsN8QnMGO~KWOQK#O;JPOKJLO`JaOhJXOvJgP_KlRqN& 1P8TJP2THOjRoOYQrOYQ=OEPeO%NgNHM%MWKKMKK+MQJ}M~KbN2KfN6K^N@KhNmLmO9N*OYO`OjQM 1O+PVNyPDNmOdN" +
            "4N.MdM5M#L4LyKzMALFMKLHN<MvNuOS 1N{Q'KQMrJqM%JTLLJRL6K3M#KCM'KGLwKML}L>M~L:N.LRNJM=O1MIO1NiPP 1Y-MdXgLTXiLFY'M5 1KhSUKQRcK=Q5JiO;J@N>I9LZItM%I|M5IpM9IpMEI|MII~MWJ4MUJ,M^J.MlJ>MhJHMrJHMzJ<M~J<N.JJN0JNN$JTN*JXN6JLN:JLNFJZN" +
            "HJ_N@JeNFK-O7KIP@KGPJK5PHK5PeKCPgKEPPKMPTKYQAKnSO 1l/NekuNVjnM+k0M5l-NV 1IIN}HeMSIKNs 1N{Q[KpO-JyN6J]MfK;N8L4O9N_Q7N}QU 1I5OIH.N*H$MlH2Mv 1J6NiI`N:IrN8IvNDJ&NDJ(NRJ8N_ 1TiPFT*OST,OITJOl 1m@PFlbO[ldOQm:P4 1OGSjMfRLMWR2MnR" +
            "< 2l|*alr*_m$*Pmc*2 2o{+Moq+Kow+Ap^+C 2e$2,dn2&eX1OhO.mjQ-3k8-%h[/Ef-1t 2fQ0>fK08gJ/)h7.LiH-?ig-Ahp.<h+.q 2dl1'd71'd%0ueL/Yf5/9fz.if|.oew0( 2h?0_h90XhY04i0/f 2a,1W`v1Ua@17ay0{bd0mb51? 2o22]nh2Vp+2<pl1tqg11q(1tp`20p+2H 2X" +
            "X4sXJ4qXR4XXu46Z&3I[G2a]u20^~1|`;1|c*2DdK2Dgg1ph~1jf=2md;3Ibv3Y[`3nYf4:Y-4R 2Ub2PV&2$V@1~ 2h;3rh'3rh%3liZ3SiH3^ 2h/5#fn4{fl4ug*4_hS4kiu4kkJ4_l`4Bmi3fms3hmD42lp4Jk_4kjj4wia4s 2Te5#SM4XT84.TN4TTo4u 2Vs4_V&4_V$4XV24FVZ4.V}4" +
            "H 2R*4kQt4iR24NR_46S14XS/4_ 2Z:;QZ0;KZ(;/ZL:NZL:6Z]9r[#9?[l8c]m82^r7r`O7UaP7-bO6:bx5UcP48cX48b|5fbK6gb#7CaP7r`[8B^Q9#]e9C[p9| 2PT5;PL5;P:4}PL4gP{5%Pu5/ 2X<53X,53WY4mX84w 2N.7MMr7MMp7GNR6eOK6(PH5SR:4wS[4oSz4ySd5/RN5S 2Wp5" +
            "CWO5;Vk5?V44qW#4oWp5; 2U96(U36&U75IT{51UM4wV65/Ve5UVc5d 2B&9pA)9l@_9M@J84@&73@&6_A%5`AI5KB_5+C;5#Cl5'C|5+D25=DF5vDe6HEz6aF@6{FB7)EY6uD46yC/79B.7jAp8$An8FB28NC?8ND]8:EQ8:EW8@CW9G 2em5he_5bf55?hp5+j95+ke5Ajz5[hh5S 2gB7vg<7" +
            "pgX7?h?6uj)6,l'5Om457n=5+oN5/pQ5Inj5;mu5Cl`5[j16Lh`71 2Ol5[Of5YP(57P65=P05K 2J&8BIt8@I|7WJ*7IJH7?Je6_K#6DKd6@L45`L]5SLN6.Kt6DK56{Ja80 2Y16TXL6TWz6*X@5pXH6(Xy68Y/6F 2e8:Te2:Nf)9Sg>8wj97-l'6@m05|mo5rko6Xj17EgF9/eg:&fY9xf^:" +
            "< 2M57IM/7GMG73Ml6VNF5|N46RMM7= 2s{6}s.6}q]6mn164n/6.o&5|r96as_6ms{6u 2X<6mV{6mVe6VVe6JV{6(WG6(X86a 2c.6ibv6ibt6_b~6Td76@dt6(fK6Fe@6L 2UA7YU37WU?7'U+6kUU6TUn6LV>6TVi6{Vc79 2bQ7QbG7Kb^7-dh6eff6XgD6kgB6qey6qdh6}cV75 2^Q7j^" +
            "A7j^?7[^U7A_R6q`;6]aV6caD6y`t75 2tx6ut[6utY6ouk6c 2QA:@PP:<O39|N&9SMW95NJ9+Pa9lQQ9lQr9dRN9KS#9'Sf80TR6{Ta6uTo7#S~8XS79SRB:( 2B>86B&86B$80B{7UD,71EI7)E|77Ej7EDa7MC[7b 2lW7rjx7Kk.7IlS7j 2Y%7~XH7~X27dX87^Xm7fY'7x 2Yv7rYf7rY" +
            "[7hYr7^Z$7h 2M-8&Le8&Lc7|M17f 2]$82[78.Zy7h[h7j]28( 2Xu8oX48_W#8ZVs8NVF8NVD8HVa80Vw7jW|7nX:8<Xe8V 2bQ:$`d9|`Y9vcN9'f77|f78(eH8o 2K|8:Kp8:Kj80L47~L68( 2rf8kqD8Bp786n^8>lC8gk]8el?8RnM82p/8*qH8: 2LH8_L08_L,8VKl8ZKj8TLa8: 2J" +
            "*8wJ(8qJ68kKA8PK'8c 2so9Wr59'q08ooF8onA9'mZ8un)8goZ8Rq(8VrE8w 2V69lTH9WTF9ITe8gUY8gU^8{Ur8{VF8_Vc8_W)9%W)91V_9C 2Js9;J>9;J89)K;8oKr8mKC97 2Lm9SL]9SLT9CKd9?Kb99L08sLe8oLg9)Lw9E 2J&;%I[:sIO:6I'91I)9'IK9- 2ZF9[Yj9WY`9IZ*97Z" +
            "H9M 2K`:4JV:,JH9MKC9GKO9OLF9U 2YI9tXa9pX_9jY-9K 2La:XL0:LKv::LX9hLi9dM59dMS9r 2Vc;-UM:eTL:eTB9jU59pU~:$Vw9|W?:0WS:0WO:DW3:LVm:k 2T8:qSY:RT(9xT.9zT.::T::J 2M%:yLs:wLs:cMf:(NX:RMz:mMM:m 2Jw;-Jm;'J_:@KW:DLF:oLD:y 2F:;YE~;YE" +
            "l;KF.;IFR;9G%:sG3:TGI:_GI:oG3;1 2TP<.SS;YS1:wRk:aRi:VS/:XSx:yTF;GT_;t 2Ot;9OG;-O9:sOt;- 2d?;~d%;|fQ;)g4:wf1;AeL;v 2N:;MN.;MM`;'Mr;)N:;E 2L<;YL4;YL2;OLX;)Lc;S 2ZR<2Yv<&X};~X$;MWz;CXi;1Y=;5YU;=Yt;WYz;jZR<* 2R*;YPq;QP8;EP.;" +
            "7Pa;AQ^;AR.;9 2Wd;vWC;rVq;;WK;AWt;^W~;p 2[3<.Z{<.Ze;tZ{;n[?;U[=;| 2dh>Tco>P`h=x__=x]y>@]w>2]c>&]R=^^A=3^z=#`G<waa=+cJ=[dO=pei=lfU=SgR='ie;Yis;Wh'=+fz=pem>D 2b)<Zaw<Xb/<Lb9<2c:;~c};|c><6c6<F 2``<k_:<k_8<P_k<J`#<_ao<X 2YI>" +
            "(Xa=pW'=[Vg=SV]=EW?=;WY=%W^<eWx<_X]=#Xk=1Xs=Y 2ZB=pYQ=hY3=AY3=1Xw<uY=<oYn<{ZD=^ 2[l=p[#=lZP=9ZH=%Zk=+[#=?[G=?[r=f 2VZ>LTk=^UY=3Uz=+VT=bVe>2 2fIB0f9B0dG@kbM?f`|?-_P>c_o>X`;>Xb5?=cJ?vd`@_fEA| 2koF8kFF,iqE;cRA'a<@&_w?Y^^?E^" +
            "`?7^r>y_6>y`3?1am?fcF@NdtAGeyB4f5BTfbBiimE' 2csFHbbF@aiE|`tEC_JD.^=CQ[tC1Z*B}YMBuYKBoYzB]ZwBP[pBT]]Be^bC)_:CEa<E7bEExbfF(ccF4f'F*e4F< 2iDDFgRC-fxBZg2B] 2W'E?V:E;UdD@VZCfW[CIX,CIXqC^X{ChXyCrX@DF 2HaJeGxJaGYJJGUJ*GEIfGEIUG" +
            "QIEG5I5G/HkH(HcH*IYHPIdHyI[I3IMI3I1H}HVIvHBIxIAJBIGJkI?K%I1K%HuJeH(K[GYKbG`K^HmL4HsLTHkLgHaLgH@LFGKLFG7MAFiM?H(MbH.NBGzNHG[N,FsN$FFNgExO;EGOGEOO5E^N}F2N}G;OMG?P&G/P&FkObEvO[EOOGEOO;EGOKE?P@E;PyE/Q9D{QMD{RcDVTLCnU%CrU9CjU" +
            "ECYUbCfV4CdUGD<UGDHUxE1UvE;U5EGTaE`SWE[S'EhR6F4R.F]QYF]PeF}P_G?PqH2O?HgNVHwN.I3KlJ(J:JL 2W#F,V*F,UvExU+EbUrEKVREKWKEpWUE~WSF( 2S'G)RsFqRcFqRDFRRNF<RsF(SOEpT,ElTDEpU#F6U#FFTmFP 2jfG5iHFih=F. 2S3GQR.GIQSFsR>FmRRG%RcG%RmG7S" +
            "/GE 2i(Grf=G1f#F{fMF}gZGEh'GI 2EIIpDeIhCzI)CnHqD(HcDaH_EQHwEWH}EOI)F0IU 2N2KfM~KbMhKGMSK'MYJyMbJyN(KC 2KCM'K3M#JiLXJRL.J_L*JyLDK9Le 2K/N0JXM^JJMCK1N* 3]T1|]N1v^715^p0H_{.a`S.La4.Hb-.,bM.Xc..]cB.Pcs.Ldn-be<,{fr,>i@+%k:)pl" +
            ";)+m{'KoH%^pM$0q>#3p5%Yo0'OnS(HmT)Wkc+5k>+Mjb+Qiu+jiF,4i,,{gN-|dx/Ab10Fai0Ja00c`W0k_{1'_>13^j1K^91W 3fA(*f7'xf7'KgV%xgX&& 3b~.Lb^.HbG.*ce,]dr*{e6*.ew'Sf%'Ef+(0f')few*ceN,(e2,Pd~,ydf-5d^-QdC-lcg.<c6.@ 3[;/Q[K/-],.y]i.D^9." +
            "4_B-O_c-Cb%+jcJ*TeF(DeN(De&)~dj*JcT+tay-G`|-l`+.H_s.@_c.P_&.X^U.m]q.u]8/5[h/= 3[t,w[n,q[z,]]V*.]i)[]o+W 3iX,{iB,yiV,@j%+zjE+njn+bl3+Ym}+=p'*XqH*$qR*&oo+1mm,*kc,Z 3QA4{PX4RPR4@Pk3GQO2>RH1MRi0qSK0>Sh06T0/zUj/bVc/AW-.wWU.:X" +
            "a+rX_,<X*.:W^/7WA/`V:0&T,13SA2*R<4$ 3[t.m[d.m[b.c]e,N]g,y]N.> 3SG4FS#42R]3hSM2>T]1/UY0cVF06WO/nY=/nYj/bZ./MZq.g]B,X]N,T[M.c[%/GZN0&YU0VY%0cWC0sVZ13Ud2&TL3^ 3jM0Ziq0Rik0Dj|.wk].Jk].2lG-Glt-' 3PX1/PR1-PR0]P}0NQG0(Qx.wRJ-GR" +
            "@.gR,/dQp0DQU0c 3SG0.S90,SY/KT4-ST..cSv/lSd/~ 3kg0sk>0ok00emH/1o$-bnS.BmL/M 3>V8o;~6*9t3;8k1z801?770Z6V0>5j0.4L0.1%0Z/[0N.R/~-~/^-=/),*-n-z/I/'0&/`061=064m/Y6./^6s/r7O028D0k9?1^<_5^?%8( 3TT/bTJ/`TJ/WUA.$Tw/OTm/^ 3[K1CZw1" +
            "CYj1+Y11'Y/0}Z:0NZk0&[S/Y]D/E]}/)^b.}_H.g]a0V[x1/ 3KO64K/60Jy5~Jy5EK14PL63GL_2NL_2.Li2$N21ONP15Ni0TO/.iO5.oO50(O-0iN:1lLw2sLR3pL651Kb6& 3U-4cT}4cTR44TN4(TV3xU93)W#1tWt1KXX17YY1;Zg1S[W1S]P1#_@/7^;0m],1x[`20Zs2<Yz24Xa28WO2" +
            "}V242 3P,1hP&1^P@0BPB1M 3Li5?LT5;LJ5%Lc3|M+3#NF1|O51)O?0oP$0cOv1MO71pNu26NX2oN.3)Md3KM;4, 3O35xNL5UNP4uN}3hOA3COf2NPi1GRR0gRT0qR81AQf1pQ-2<Po2_PB3[Of59 3Vk1lVN1hVH1^W'13Wd1#Xk0yXe1'XL1'Wh1; 3J*79Ih7+I`6NJ04mJT4(J{3^Kh39L" +
            ".2sL:2:L@1'LJ1ILN2BL&3;J}4DJi59J]6BJ@7' 3jM1diN1Uia1Kjh1M 3O'2]Ny2ZO%2JOW1tOh1pO^22 3X84cWS4VWG4BW'42Vm3tW|2uXm2H[M2JZ:3%Y93bXi4&XB4L 3M57)Ly7%L_6oL_6:M;4XMd3lN*3ENZ3%OC2eO)3CNH3|N44DM[6F 34DB$3'B$2VAx1YAW1)A70R@a/j?[-p;" +
            "h,{:F*w8>(q6T'?5O%z4o$m4R#h4V##4k##4T$04:$m4:&&4V&s4w((5W*B79,48s-39r-d:R.X;x0&>g0w@(1U@c2VA/3+A74,A755A'7+@N8m?n::?)>2<:>{;n?t;M@P;AB.;IBZ;YBs;nC1<,CE<PC=<eC/<kBk<kAA<N@L<N?S<c>V=7;K?I9v@>6VAS 3P]9?PN99P_8aP_8(Q)7nQA7jQ" +
            "K8(QG8]Q)9+ 3P<9?P$9;O`9'OI8]P(8>P.8u 3bf;v`|;f`z;`br;Qco;9dd;1f9:mfA:aft:Ffz9ti093j^8wl[8{n59;oB9`q2:coJ9xnQ9`m(9Kk.9Ki@9leL;=cw;j 3fE;zem;zek;tf=;Qhh:LjY9pks9`m@9`nh9~my9tl/9tjb:,i0:] 3yD?)w2=duH<ksB<&qT;^p;;QnQ;Yj~<Fi" +
            "@<si0<sh~<ej-;^j~;EnM:ipG:mph:yqP:}rn;=u(<.w&=;x[>H 3eD=`d`=`d==UeP=/f[=5f5=K 3F.?AF&?AEl?'EO>>EO>.EY>$F&=lF4=nF,>: 3Gd?IGM?7G9>oG'=pGn=r 3IA?vI'?`Hs?/Hu=tIC=zI;>> 3DqC5DFBkCzB.CUA1CA@@C->cCl>(D4>(DR>BDJ@mDVB*DsC# 3KSB,K" +
            ")AbJT@DJP?KJT>JJZ>DKI>RKA@} 3@@?1@.?#?x>H@F>J 3BNBPAlAjAOA)A3?tA->aAA>aAK>kAd?OAz?fB8?lB8AE 3B.?QAl?3Ab>eB4>k 3L}AGLcA1LJ@XLF?WLL?QM'?S 3NkASNXAIN@@yN0@8N2?vNu?xNi@y 3PLA[P6AEO~@qOv@<P$@6PZ@< 3e8J8csIhb=H{^bFT^/Er^?Eb^;E" +
            "A^EE?_BExbIH>dKIGe6J. 3d`I#d3HkbbGn_uEM`KE`aTFHbjGQd?HVdbHy 3FsIWFNIOF:I;ErI+EhHuEdG|EpFwF0F*FJEhFPEjFPGGG%I=G%II 3OWG-O1G+O1F>OGEhOnFoOnG# 3M%F@LkF:LkF&M9EpMGF2 3MrGvMOGtMOG#M[FVMjFHN4G`N.Gn 3KWG1KIG/KEFZKpFLL&FwKtG) 3J" +
            "*GnJ$GlI|GGJ$G'JBF}JTGOJ>GU 3L(HcKnH]KnGpKzGCL0G1LRHT 3HyHFHoH@HgGpHNGlHXG=HgG?I+H8I+H@ 3EUHVDZHLDPGEE-GIEGGSESG| 3G7HZG%HXFqH(FqGhF{GUG)GWG1H$GEHLGEHT 3JNI3J,I1J,HHJBGnJLGpJLH,JmH}JgI+ 3H]IOH:IIH>HTHTH*H{I9HuIG 3k6KUj)K" +
            "=isK+j=K1 3MUMWL*L(KnKSKtKIMCM-MWMM 3U-OjTsNVTiK~U/LD 3M^N}M?N_M)MKMOMv 3N:OYN0OWN&NPN4Nc 4QI9dPi9dN{93Nq9-Ni8mP(86P.8uP:95PH9?PZ8yP_7xQ~7=R<8$R88eQt9IQb9[";
    }
}
