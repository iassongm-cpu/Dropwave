using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Dropwave
{
    // The visor and two wing decks sit beneath the live WPF controls.
    internal static class VisorShell
    {
        public static ImageSource Create()
        {
            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen())
                new Shell(dc).Draw();
            var image = new RenderTargetBitmap(1120*2, 540*2, 192, 192, PixelFormats.Pbgra32);
            image.Render(visual);
            image.Freeze();
            return image;
        }

        sealed class Shell
        {
            readonly DrawingContext dc;
            readonly Dictionary<string, Brush> brushes = new Dictionary<string, Brush>();
            const string Void = "0D1320", Edge = "212838", Pearl = "FFFFFF E8EDF5 C6D0DC ABB7C7 F7FAFF CAD3DF";
            const string Metal = "9AABBC 435061 2C384B 171E30 414A5C";
            const string Alloy = "DDE9F5 A2B4C7 526682 23354C 8196AC E3F0FF";
            const string Ice = "F6FEFF 95FBFA 45D1D4 358A9D";
            public Shell(DrawingContext context) => dc = context;

            // Prefix > for an axial highlight across a vertical panel, / for a facet.
            Brush Paint(string spec)
            {
                if (spec == null) return null;
                if (brushes.TryGetValue(spec, out var brush)) return brush;
                var end = spec[0] == '>' ? new Point(1,0) : spec[0] == '/' ? new Point(1,1) : new Point(0,1);
                string[] colors = spec.TrimStart('>', '/').Split(' ');
                Color ColorOf(string hex) => (Color)ColorConverter.ConvertFromString("#" + hex);
                if (colors.Length == 1) brush = new SolidColorBrush(ColorOf(colors[0]));
                else
                {
                    var g = new LinearGradientBrush { StartPoint = new Point(0,0), EndPoint = end };
                    for (int i=0; i<colors.Length; ++i)
                        g.GradientStops.Add(new GradientStop(ColorOf(colors[i]), (double)i/(colors.Length-1)));
                    brush = g;
                }
                brush.Freeze();
                brushes[spec] = brush;
                return brush;
            }
            Pen Outline(string s, double w) => s == null ? null :
                new Pen(Paint(s), w) { LineJoin = PenLineJoin.Round };
            void Part(string coordinates, string fill, string edge=Edge, double width=1.4) =>
                dc.DrawGeometry(Paint(fill), Outline(edge,width), Geometry.Parse(coordinates));
            void Etch(string coordinates, string edge="FFFFFF", double width=1) =>
                Part(coordinates,null,edge,width);
            void Recess(double x, double y, double w, double h, double r, string color, string border, double stroke) =>
                dc.DrawRoundedRectangle(Paint(color),Outline(border,stroke),new Rect(x,y,w,h),r,r);
            void Both(Action side)
            {
                side();
                dc.PushTransform(new ScaleTransform(-1,1,560,0));
                side();
                dc.Pop();
            }
            public void Draw()
            {
                Both(Wing);
                Both(Antenna);
                Part("M378,273 Q363,123 451,63 Q498,32 560,36 Q622,32 669,63 Q757,123 742,273 Q733,359 672,417 L616,487 Q560,539 504,487 L448,417 Q387,359 378,273Z",Metal,Void,3);
                Jaw();
                Both(Temple);
                Face();
                Visor();
            }

            void Wing()
            {
                // The leading edge sweeps into the pivot at each temple.
                Part("M394,106 C266,103 128,104 62,112 Q20,118 13,161 C5,218 6,339 20,385 Q28,417 66,420 L335,428 Q386,429 412,396Z",Alloy,Void,2.8);
                Part("M381,113 Q175,101 63,114 Q17,119 12,180 Q4,268 18,369 C21,397 31,413 66,416 L371,420Z","F8FCFF AAB3C1 8090A5 C2CCDB 384659 121929",Edge,1.8);
                Part("M373,99 C307,112 172,104 66,114 C27,118 17,138 15,168 C11,212 11,315 21,375 Q25,407 55,412 Q148,416 330,421 L387,404Z",">E6EBF4 FCFDFE D5DEEA B9C6DA D1DBE9 9DAFC1","384555",1.5);
                Part("M331,115 L70,117 C33,118 22,137 21,165 L20,348 C23,391 26,402 56,408 L333,416 357,388 356,138Z",Pearl,"F4FAFF",1.5);
                Part("M63,122 Q29,124 26,153 C23,191 23,347 29,383 Q31,400 48,405 L346,411 347,122Z","EEF3F9 F9FBFE F3F6FB DFE7F1 EFF4F8 C6D4E2 DDE4EE","97A5B5",1);
                Etch("M30,162 Q30,127 62,126 H322 M26,202 Q25,162 31,146","FFFFFF",2.8);
                Etch("M19,351 Q20,372 25,387 M23,272 Q22,301 25,333","5F7287",.9);
                Part("M70,115 L136,110 298,106 320,116 271,120 H86Z","8C9CB2 F9FAFD 6C7E92","536275",1);
                Part("M93,115 L134,112 259,109 271,113 246,116 H104Z",Metal,"273447",.9);
                Part("M108,114 L135,112 242,111 247,113 146,115Z",Ice,null);
                for (int i=0; i<5; i++)
                {
                    dc.PushTransform(new TranslateTransform(276+6*i,108));
                    Etch("M0,0 L6,8","5D6A78",1.8);
                    Etch("M2,0 L8,8","FFFFFF",1);
                    dc.Pop();
                }
                Part("M65,408 L249,411 293,419 110,415Z","53657C 162134 566D85","536477",.8);
                Etch("M109,411 L226,414","DEE8F3",1);
                Part("M311,108 Q340,102 369,88 L393,109 401,412 358,433 304,421 Q341,405 341,374 V158 Q341,131 311,108Z",Metal,Void,1.8);
                Part("M327,108 L363,95 375,409 352,427 317,420 341,405 V135Z",">E5EDF8 9DABBF 475264 0D1220","2F3E51",1.1);
                Etch("M337,121 L345,134 V402 L335,415","F4F7FB",1.2);
                Etch("M344,200 V316","26384E",2);
                Etch("M345,236 V290","6FDFE8",1.5);
                // Cast shadow of the faceted side guards on the pearl deck.
                Part("M297,125 Q325,164 323,213 V343 Q325,399 337,408 L395,408 V116Z",">0010182C 0E10182C 5C10182C AE10182C",null);
            }

            void Antenna()
            {
                // Twin swept, tapered antenna blades with ceramic backs.
                Part("M378,183 Q365,131 342,14 Q355,5 376,9 C397,52 414,95 427,149 L413,191Z",">F9F9FC EEF3FB C2CFDD 8F9DAC",Edge,2.1);
                Part("M343,15 Q353,9 366,11 L404,139 376,144Z","/FDFAFB FFFFFF E7ECF3 D8E3EF",null);
                Part("M366,10 L376,10 Q412,94 422,137 L405,145Z","/EBF0F6 B7C4D4 8998AD",null);
                Etch("M348,17 L370,126","FFFFFF",2.2);
                Part("M362,91 L369,80 Q386,74 405,96 L422,138 382,180 371,154Z","/FCFCFF E6ECF3 ABB9CB","424D5F");
                Part("M368,87 Q384,78 396,92 Q391,110 379,138 L374,126Z","FDFEFF C3CCDA",null);
                dc.PushTransform(new RotateTransform(-17,382,104));
                dc.DrawEllipse(Paint("7B8AA3 EFF4FF B8C6D6"),Outline("434F61",1),new Point(382,104),8,14);
                dc.DrawEllipse(Paint("FFFFFE DFE6EC B8C3D3"),Outline("24354B",1),new Point(382,100),6.5,8);
                Etch("M378,99 Q379,93 384,94","FFFFFF",2);
                dc.Pop();
                Part("M377,143 L393,118 419,116 424,172 383,190Z","182236 66768A 172234","0B1622",2);
                Etch("M382,147 L397,124 413,123","B4C0CD",1.6);
            }

            void Jaw()
            {
                // The chin is one uninterrupted ceramic piece with a darker
                // underside and broad left-hand reflection.
                Part("M397,266 H723 L700,381 Q677,451 594,518 Q560,542 526,518 Q443,451 420,381Z",Metal,Void,3.2);
                Part("M402,286 C423,328 500,351 560,354 C620,351 697,328 718,286 L703,347 Q688,417 624,484 C593,515 580,531 560,531 C540,531 527,515 496,484 Q432,417 417,347Z",
                    ">8B9BB4 D7DFE9 F7F7FA F8F9FB E7EAF0 B3BFCE 7B8AA4",Edge,2);
                Part("M414,320 Q476,382 560,378 Q644,382 706,320 L698,355 Q688,401 630,465 Q590,509 560,525 Q524,513 478,454 C437,405 424,362 414,320Z",
                    "/FFFFFF FCFBFA F4F4F8 EDEEF3 C3CCD9",null);
                Part("M669,348 L707,317 Q694,384 678,405 C654,441 630,480 583,519 Q569,531 553,529 Q625,480 658,389Z","/C9D3DF B1BDCF 889AB0",null);
                Part("M439,355 Q455,407 502,472 Q444,412 423,341Z","B1FFFFFF",null);
                Part("M407,305 Q470,363 560,363 Q650,363 713,305 L699,352 C659,390 610,396 560,396 C507,396 453,385 421,352Z","/6F8094 A1B0C2 E7EDF6 738197","656E81",1);
                Part("M410,309 Q480,367 560,368 Q640,367 710,309 Q693,374 596,385 Q541,392 483,376 Q426,359 410,309Z","F0F1F5 FCFCFD CBD2DE","424F64",1.3);
                Etch("M458,370 Q527,403 618,388","FDFEFF",2.8);
                Etch("M486,465 Q539,524 556,526","FFFDFD",2);
                Etch("M560,521 Q575,516 597,495","E1E5ED",1.5);
            }

            void Temple()
            {
                Part("M360,252 Q342,164 406,108 L443,115 436,366 411,432 393,434 355,362Z","101926 6A7A8D 192135",Void,2.3);
                Part("M367,290 L402,312 L414,405 399,434 391,431 369,403Z",Metal,Edge);
                Etch("M381,339 L391,398 400,408 M385,345 L394,392 403,403","8091A6",1.5);
                Part("M348,266 Q336,202 364,150 Q379,121 404,102 L427,100 418,167 399,279 357,303Z",">9DABBE FFFFFF E1E6F0 B8C3D1",Edge,2);
                Part("M357,239 Q354,156 402,109 L421,104 388,180 386,270 355,278Z","/FFFFFF E5EAF2 D3DAE5",null);
                Etch("M348,250 Q340,204 364,158 M359,196 Q366,145 404,110","FFFFFF",2.2);
                Part("M352,267 Q351,325 368,384 L397,439 Q405,447 414,421 L438,352 403,301 399,275Z",">ADB9C9 E9EDF4 FBFCFF B2BFCF",Edge,2.2);
                Part("M352,269 L363,272 Q373,352 380,379 L402,438 372,389Z","/F4F5F8 B5C2D4 788EA5",null);
                Part("M367,274 L398,278 415,337 414,404 404,422 384,378Z","/FFFFFF F7F6F8 D5DFEA",null);
                Etch("M357,272 Q358,323 373,381 L397,431","F7FBFF",2.2);
                Etch("M353,269 L397,277 M365,274 L373,323 M411,422 L434,352","667583",1);
                Part("M373,328 Q380,327 406,337 L419,354 406,409 383,386Z","/CFD7E4 FFFDFB B3C1D1","43556A",1.5);
                Part("M379,336 L404,343 413,356 404,396 389,383Z","/F3F5FB 8F9FB6 BBBFD4","738298",1);
                Part("M384,342 L402,347 408,356 402,383 391,373Z","050811 111D2E 313B4D",Void,1.5);
                Etch("M391,370 L401,374 406,358 M390,365 L401,369 406,353","516072",1);
                Etch("M380,337 L385,375 M390,384 L403,397","FFFFFF",1.7);
                Etch("M359,286 L364,311 M363,288 L366,304","617180",1.3);
                Part("M414,336 L435,349 438,365 418,405 409,417Z",">5D7187 26374D 0D1723",Edge,1);
                Etch("M424,361 L426,373 418,392","9EAEBD",1);
            }

            void Face()
            {
                // Seam lines follow the curvature of the shell, widening
                // from the ceramic crest toward the temple.
                Part("M383,283 Q368,223 387,159 Q409,79 482,54 C521,39 599,39 638,54 Q711,79 733,159 Q752,223 737,283 L684,325 436,325Z",">9AAAC0 E7EFF9 F4F6FC E6E8EE D7DAE5 93A1B4",Edge,2);
                Part("M388,232 Q377,138 433,95 Q491,33 607,49 Q685,65 715,124 L672,186 480,232Z","/FFFFFE F1F1F5 DADFE8",null);
                Part("M636,67 L679,83 Q741,123 737,264 L710,278 694,171Z","/B4C1D4 E1E6EF 9CAFBF",null);
                Both(() =>
                {
                    Part("M388,249 Q380,153 433,99 L452,88 420,212 404,273Z","/FFFFFF DEE5EE B4C3D4",null);
                    Etch("M385,233 Q380,115 470,63","FDFEFF",2.3);
                    Etch("M404,179 Q411,121 443,99 M412,229 Q400,149 456,93","7F8BA1",1);
                    Part("M405,154 Q412,125 419,121 L410,153Z M415,153 Q418,136 430,119 L420,150Z M401,170 L404,159 408,158 406,169Z M412,169 L414,157 418,155 416,167Z",Void,null);
                    Etch("M409,159 L406,170 M420,156 L417,167","FAFCFF",1.6);
                    Etch("M428,110 Q459,80 489,82 M439,98 Q471,71 494,72","4D5F77",1.2);
                });
                Part("M458,145 C460,109 473,66 501,46 C524,31 596,31 619,46 C647,66 660,109 662,145 L645,191 C613,216 507,216 475,191Z","/F9FCFF E9EAEE C7D2DE 95A4B4",Edge,1.6);
                Part("M461,144 Q471,52 516,43 Q567,31 605,42 Q628,47 645,95 L607,170 542,195 476,185Z","/FFFFFF F7F5F7 E8EAF2 DADDE7",null);
                Part("M468,159 Q475,53 522,45 Q488,61 479,170 L474,176Z","BBFFFFFF",null);
                Part("M611,44 Q664,93 661,145 L644,188 607,198 Q617,119 611,44Z","/E4E8F0 D3D8E1 A3AEBE",null);
                Etch("M501,48 Q533,34 592,41 M468,112 Q480,59 506,47","FFFFFF",2.4);
                Etch("M492,78 Q477,123 482,150 M628,78 Q643,123 638,150","8191A8",1);
                Etch("M492,81 Q479,130 484,146 M630,82 Q645,123 640,148","FFFFFF",1);
                // Recessed optical sensor beneath a flush smoked cover.
                Part("M520,153 L526,97 Q527,85 539,85 H581 Q593,85 594,97 L600,153 Q603,176 581,179 H539 Q517,176 520,153Z","F9FCFF C5CEDE ACBACC ECF2FB","748397",1.4);
                Part("M523,154 L529,98 Q530,89 540,89 H580 Q590,89 591,98 L597,154 Q599,173 579,175 H541 Q521,173 523,154Z","314257 7889A1 A5B0C4 CAD3DB","39475D",1.4);
                dc.DrawEllipse(Paint(Alloy),Outline(Edge,1.2),new Point(560,130),28,29);
                dc.DrawEllipse(Paint("081D2B 32455D 70849C"),Outline("C1CEDC",1),new Point(560,130),24,25);
                dc.DrawEllipse(Paint("/7A9EB1 0B1D2E 5293A2"),Outline("0C162A",1),new Point(560,130),18,19);
                dc.DrawEllipse(Paint("19475A 0D2334 17A9A7"),Outline("CACEDD",1),new Point(560,130),11,11);
                dc.DrawEllipse(Paint(Ice),null,new Point(563,127),4.2,4.2);
                Part("M529,99 Q533,92 540,92 H581 Q589,92 590,100 L591,105 Q546,125 531,169 Q521,164 524,153Z","/E0FFFFFF B5F3F6FE 329CAFC4",null);
                Etch("M532,114 L534,100 Q536,95 546,95 H575","F2F6FF",1.6);
                Etch("M586,133 L588,150 Q589,163 575,168 H567 M534,155 L541,165 H552","495F74",1.4);
            }

            void Visor()
            {
                Part("M386,197 Q387,161 411,164 L500,187 Q560,195 620,187 L709,164 Q733,161 734,197 L728,278 Q727,306 704,322 C665,353 617,370 560,370 C503,370 455,353 416,322 Q393,306 392,278Z","1F2A40 111A26 050B13 435666",Void,2.8);
                Part("M393,197 Q394,169 415,173 L500,192 Q560,203 620,192 L705,173 Q726,169 727,197 L722,278 Q721,301 700,316 C661,347 615,363 560,363 C505,363 459,347 420,316 Q399,301 398,278Z","062128 073036 061D25 05232D 063837","060F16",2);
                // Edge reflections stop outside the area reserved for text.
                Both(() => {
                    Part("M394,200 Q395,173 415,176 L492,194 519,204 C473,197 424,191 405,218 L400,273Z","226260 0E4B4C 031D2D",null);
                    Part("M396,192 L398,183 Q402,173 415,176 L430,180 400,227Z","8C97F5EB 299DF5EC 0ACDFEFF",null);
                    Part("M400,269 L410,295 Q431,331 497,347 L532,357 Q451,346 420,314 Q401,299 400,269Z","011622 033437 318C89",null);
                    Etch("M395,211 Q393,167 419,177 L481,191","66A2A9",1.1);
                    Etch("M401,215 L404,270 M408,283 L409,295","386064",1);
                    Etch("M406,298 Q451,353 552,361","4B888B",1);
                    Etch("M395,173 Q401,161 417,166 L492,185","DEE4EB",1.6);
                });
                Etch("M400,198 Q402,177 414,181 L456,189","CDF5F6",1.9);
                Etch("M437,206 Q537,222 614,205","1A748B98",1.3);
                Etch("M455,338 Q558,391 665,338","97F5F8",1);
            }
        }
    }
}
