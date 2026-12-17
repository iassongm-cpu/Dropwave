using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Dropwave
{
    // The eyes and two wing decks sit beneath the live WPF controls.
    internal static class Ronin
    {
        public static ImageSource Create()
        {
            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen())
                new Shell(dc).Draw();
            var image = new RenderTargetBitmap(1120*2, 540*2, 192, 192, PixelFormats.Pbgra32);
            image.Render(visual);
            // A broad studio light above and to the left breaks the symmetry
            // of the tooling. Fine grain keeps the coated surfaces satin.
            int w = image.PixelWidth, h = image.PixelHeight;
            var data = new byte[w*h*4];
            image.CopyPixels(data,w*4,0);
            var grain = new Random(391);
            for (int x=680;x<1560;x++)
            {
                double a = (x-1120)/440.0;
                double fade = Math.Min(1,(1-Math.Abs(a))*7);
                double value = 1 - fade*(.014 + a*.085 + .05*a*a);
                for (int i=x*4;i<data.Length;i+=w*4)
                {
                    if (data[i+3]!=255) continue;
                    double noise = (grain.NextDouble()-.5)*5.8*fade;
                    for (int c=0;c<3;c++)
                        data[i+c]=(byte)Math.Max(0,Math.Min(255,data[i+c]*value+noise));
                }
            }
            var result = BitmapSource.Create(w,h,192,192,PixelFormats.Pbgra32,null,data,w*4);
            result.Freeze();
            return result;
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
                Part("M345,237 L359,157 402,86 477,48 643,48 718,86 761,157 775,237 757,369 702,449 659,450 622,482 586,498 534,498 498,482 461,450 418,449 363,369Z","232A3A 040711 181F33 0B111D",Void,2);
                Both(Helmet);
                Both(Optic);
                Mask();
                Both(Cheek);
                Both(Brow);
                Both(Fin);
                Crest();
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



            void Rivet(double x, double y, double r)
            {
                dc.DrawEllipse(Paint("0A101B 384354 E3E9F0"),null,new Point(x,y),r,r);
                dc.DrawEllipse(Paint("081018 232835"),null,new Point(x,y),r*.68,r*.68);
                dc.DrawEllipse(Paint("666F7A 262C37"),null,new Point(x,y),r*.43,r*.43);
            }

            void Helmet()
            {
                Part("M347,223 L357,158 391,99 466,53 534,33 535,171 382,221Z",">8998AB D5DDE3 FAFAF8 8F9EB0 485260",Void,2);
                Part("M365,156 L396,102 471,55 525,41 489,116 405,163Z","/FFFFFF F8FAF9 C3CFDE",null);
                Part("M464,60 L472,47 518,37 518,115 495,104Z",Metal);
                Part("M380,137 L414,93 437,82 398,162Z","EDF0F6 7C8CA4",null);
                Etch("M365,148 L398,102 465,60 495,51","FFFFFF",2);
                Etch("M368,179 L395,128 421,113 M455,94 L481,60","596675",1.2);
                Part("M347,176 L358,158 377,147 395,139 383,270 362,318 350,307Z",">A5B2C0 F5F8FD B8C3CF 687389",Void,1.8);
                Part("M350,179 L359,164 366,161 372,229 363,271 350,256Z","708195 3E495F 2A303F",Edge);
                Part("M354,186 L363,173 365,210 354,223Z","090E16 1D242F",Void);
                Etch("M357,217 L363,211 362,179","697282",1.1);
                Part("M348,249 L363,262 359,285 350,279Z",Metal,Void);
                Rivet(356,265,3);
                Part("M375,287 L405,249 416,297 453,410 447,460 409,441 371,340Z",">7A849A 1D2330 040814 1B2336",Void,2);
            }

            void Optic()
            {
                Part("M386,184 L451,177 560,216 560,310 432,308 388,271Z","01070E 242C3A 323B4C 090F18",Void,2);
                Part("M397,193 L418,193 543,238 542,289 443,279 404,238Z",">384252 0F151F 202732 090C13",Void);
                Part("M404,192 L544,239 535,272 445,265 409,235Z","101520 263544 808F95 4C5A66","09101B",2);
                Part("M410,199 L538,243 L532,266 L449,259 L414,233 Z","071015 061C23 00232B 064240","021217",2);
                Etch("M415,233 L449,258 531,265 537,244","3EFCE7",1.5);
                Etch("M412,201 L536,244","08665E",1.2);
                Part("M396,230 L415,249 426,254 445,270 493,274 502,268 540,275 560,265 561,309 441,304 390,261Z","8C2A31 C93745 8D1026 570919",Void,2);
                Part("M412,254 L444,273 493,277 501,271 538,279 560,270 560,287 446,288Z","/E57071 E43346 8B1428",null);
                Etch("M442,271 L494,276 502,270 537,277 557,268","ED7B82",1.4);
                Etch("M458,274 L455,291 M505,272 L502,297","3A1223",1.8);
                Rivet(427,258,2.9);
            }

            void Mask()
            {
                Part("M403,266 L503,288 535,279 560,276 585,279 617,288 717,266 694,383 625,471 588,504 532,504 495,471 426,383Z","5E6A7D 1D2943 121C29 474D59",Void,3);
                Both(() => {
                    Part("M404,267 L503,287 539,279 560,278 560,475 519,489 465,437 429,376Z",">8F9BAC CFD9E5 E0E6ED E9E9ED F5F5F4",Edge);
                    Part("M404,268 L454,281 483,411 520,489 457,428 425,382Z",">3B475B 7D8DA6 B7C3D2 D9DFEA",null);
                    Part("M441,275 L501,284 536,276 560,275 V282 L509,295 495,298 442,288Z","F7FAFD A3B4CC",null);
                    Part("M507,294 L536,282 560,281 560,381 519,401 503,465 485,430Z","/FDFDF9 E6E8ED B8C1D0",null);
                    Part("M473,400 L511,459 522,487 493,462 462,421Z","/D8E1E9 8C9BAE 718197",null);
                    Etch("M505,298 L491,376 486,423","BBC3CD",.8);
                    Etch("M444,278 L501,289 538,280","FFFFFF",2);
                    Etch("M454,285 L467,355 461,381","718298",.8);
                });
                Both(() =>
                {
                    Part("M439,420 L462,418 499,465 518,483 523,496 502,487 464,453 443,449Z","/3A4A60 0A1021 222D43","020913",1.4);
                    Part("M451,428 L457,424 490,463 509,481 493,474 468,451 451,444Z","67758A 192235 455166",null);
                    Part("M468,443 L493,468 507,478 496,474 461,443Z","1A2032",null);
                    Etch("M461,432 L470,447 491,467 M463,425 L474,440 502,470","8391A3",.9);
                    Etch("M481,459 L483,452 M487,465 L489,458 M493,470 L495,463","14192A",2);
                    Rivet(477,453,2.3);
                });
                Part("M560,281 L583,284 612,298 634,425 616,465 604,396 560,378Z","/A0ADBC C7D0DE E8EBED",null);
                Etch("M560,283 V375","CAD4E1",1.5);
                for (int i=0; i<3; ++i)
                {
                    dc.PushTransform(new TranslateTransform(0,i*25));
                    dc.PushTransform(new ScaleTransform(1-i*.065,1,560,310));
                    Part("M513,311 L539,294 H581 L607,311 608,325 580,308 H540 L512,325Z","646D7B A9B5C2 E8F0F7",null);
                    Part("M514,311 L540,296 H580 L606,311 607,320 580,305 H540 L513,320Z","030509 151D28 26323D",Void,.8);
                    Etch("M513,323 L540,307 H580 L607,323","FFFFFF",1.6);
                    Etch("M518,312 L541,298 H578","55585F",1);
                    dc.Pop();
                    dc.Pop();
                }
                Etch("M532,377 L517,406 M588,377 L603,406","EFF2F8",1.3);
                Part("M510,425 L535,375 585,375 610,425 598,470 585,490 H535 L522,470Z","A1AABA 5B6A80 444E61",null);
                Part("M514,424 L535,386 H585 L606,424 602,491 589,527 H531 L518,491Z",">5B0E23 B92234 9D0B24 720B22 450E1C","29121B",2.3);
                Part("M534,389 H585 L602,423 592,459 H528 L518,423Z","620F20 C92B3B F45352",null);
                Part("M518,424 L542,437 542,505 530,520 520,487Z","D7313A B5212B 740F1E",null);
                Part("M542,437 H578 L581,503 572,519 H548 L539,503Z","ED5053 E02C39 B91425",null);
                Part("M578,437 L602,423 600,483 588,517 580,503Z","/9A0D21 800F20 4B1427",null);
                Etch("M519,424 L542,437 H578 L601,424","771024",1.2);
                Etch("M520,427 L542,439 H575 M541,439 L540,498","FF7260",1.2);
                Etch("M517,429 L536,439 535,498 530,511","8E1D30",1);
                Etch("M584,446 V496 L589,509","510C1E",1);
                Part("M532,518 H588 L585,526 H535Z","89132A 450F20",null);
            }
            void Cheek()
            {
                // Chamfered porcelain guards over a black radiator stack.
                Part("M357,281 L376,228 393,239 408,276 453,292 476,407 457,455 405,477 359,420 344,335 346,298Z",">8C97AA E4EAF4 F7FAFF C3CDD8 7A8CA4",Void,2);
                Part("M346,308 L373,265 395,261 398,288 370,352 362,409 349,349Z","/FFFFFF E6EAF2 B3BCCC",null);
                Part("M357,304 L383,266 404,277 450,295 455,342 441,424 405,465 368,417 351,331Z","/E8EAF0 F5F6F9 DDDDE0 B5C1CD 879AAF",null);
                Part("M389,282 L411,300 429,397 413,443 389,434 363,414 359,381Z","/F8F8F8 F1F1F6 D1D7E2",null);
                Part("M405,293 L446,304 466,405 449,424 429,422Z","/C2CEDD A5B2C4 687993 596B82",null);
                Part("M451,301 L473,406 455,451 406,473 420,451 445,436 458,403Z",">7D8FA6 405069 202B3E",null);
                Part("M348,307 L354,300 363,393 376,430 402,468 371,434 358,411Z","BCC9D8 98A9BC 536378",null);
                Etch("M347,305 L376,251 390,259 395,279 442,298","FFFFFF",2.2);
                Etch("M366,282 L377,272 392,276 396,295 407,306 418,354 412,370 423,405","667388",1.2);
                Etch("M365,285 L378,274 390,277 M397,298 L405,309 416,355","FFFFFF",1);
                Part("M364,326 L368,313 402,329 409,357 406,381 419,410 403,441 381,419 365,364Z","FFFFFF 8E9AAC 55657A C2CBDB","53647C",1);
                Part("M369,326 L372,321 397,334 406,362 402,384 414,410 402,431 386,414 368,362Z",Metal,"2F3949",1.5);
                Part("M375,331 L392,339 400,364 398,385 407,407 400,418 390,407 373,360Z","050812 111821 020611",Void);
                for (int i=0; i<5; i++)
                {
                    dc.PushTransform(new TranslateTransform(i*2.9,i*13));
                    Part("M375,340 L391,348 392,353 377,347Z","A3B1C1 323E52 18202E",null);
                    dc.Pop();
                }
                Etch("M366,328 L367,365 384,416 403,437","F7FCFF",1.6);
                Part("M414,311 L425,314 431,351 420,346Z","373E4C 182232","8B99AD",1.2);
                Etch("M419,316 L424,342","BDCCDE",1.1);
                Rivet(388,304,3.5);
                Rivet(427,431,3.6);
                Etch("M441,306 L459,403 450,432","E4EAF2",1.3);
                Etch("M433,364 L436,382 M435,364 L438,382 M437,365 L440,382","657388",1.1);
            }

            void Brow()
            {
                // The blade of the brow casts a continuous shadow over the glass.
                Part("M343,175 L367,132 418,115 508,146 560,202 560,254 538,245 414,199 396,205 394,239 365,245 345,225Z","1F2639 434C5C 121623 07090F",Void,2.2);
                Part("M348,178 L412,153 446,164 560,212 560,249 534,236 423,196 392,186 383,216 367,221 348,211Z","9DAABA 465364 1B2436 0E121B",null);
                Part("M355,183 L389,174 421,180 540,226 557,244 543,242 416,196 398,195 386,220 355,211Z","9FABB9 646E7C 333A48",null);
                Part("M374,198 L405,187 412,196 393,203 390,228 368,235Z","/0E1727 384050 080D14",null);
                Etch("M395,192 L419,192 542,237","050A11",2);
                Part("M345,188 C359,141 386,98 444,80 L523,91 560,156 560,230 541,230 Q460,198 409,182 L381,196 361,211 343,209Z","/F2F5F9 C1CCDB EFF0F5 D0D7E1 99A9BC",Edge,1.5);
                Part("M349,180 L375,141 420,108 480,98 450,151 397,161 358,195 347,196Z","/F9FAFC EDEFF5 B4C1CF",null);
                Part("M343,207 L348,184 377,154 415,146 483,168 494,197 432,174 397,172 360,204Z","/F8FBFE ECEEF3 C7D1DB A6B3C4",null);
                Part("M349,207 L384,176 413,169 486,193 549,226 536,226 407,182 382,196 360,210Z","E6EBF4 AFB8C8 8594A2",null);
                Etch("M349,205 L384,175 413,168 487,193 545,223","FFFFFF",1.8);
                Etch("M345,193 L377,156 417,148 441,155","AFB7C4",1);
                Etch("M347,197 L379,158 414,151","FFFFFF",1.7);
                Etch("M369,151 L392,126 419,116 M401,180 L423,185","6A778B",.9);
                Rivet(377,201,3);
                Rivet(460,204,2.6);
                Part("M454,167 L506,170 560,213 560,238 535,223 487,201Z","/8995A5 2D384F 7C93AA",null);
                Part("M452,166 L539,166 560,186 560,237 531,224 513,199Z","/F0F1F5 CED6E0 8093AC",null);
                Etch("M463,171 L513,198 532,223","ECF2FA",1.7);
            }

            void Fin()
            {
                // Secondary gunmetal rail and thin bevel under each gold plate.
                Part("M196,9 L280,28 359,52 392,56 445,83 523,93 532,151 480,154 451,137 414,128 368,104 316,70 242,44Z","FFEEB4 8E7344 594F41 A48661","312D2D",2);
                Part("M226,31 L342,68 402,95 442,119 486,132 461,155 398,130 372,105 311,70Z","F6E7C6 9E8B6B 342D2C","635645");
                Part("M357,85 L410,106 478,128 462,152 410,140 391,129Z","/EBEAF0 969BA4 677389","685D4F");
                // First, hinge and root sections are split on alternating axes.
                Part("M196,9 L289,30 321,53 313,74 264,54 233,37Z","/F9E6A0 FFF1BA F3CF79 D2A353","4C4132",1.1);
                Part("M202,12 L286,32 318,52 280,45 241,32Z","/FFFECA FAE7A5 DDB35E",null);
                Part("M238,33 L281,46 316,53 312,72 270,55Z","/B89850 FCEA9F CE9A4D",null);
                Part("M276,29 L285,36 281,55 273,51Z","71532E B48D4B 785530",null);
                Etch("M279,30 L287,35 283,56","FFFAC3",1.7);
                Part("M292,32 L355,48 381,73 361,97 315,74 323,52Z","/FFEC99 FFF5C3 E2B665","625032",1.1);
                Part("M319,62 L378,75 361,97 314,74Z","/C9A458 F6DA88 FFF2A4",null);
                Part("M356,49 L393,54 440,78 421,105 383,77Z","/FFEFAA FCF4C1 E4C06F","5C4B2D");
                Part("M382,77 L421,106 416,134 387,119 361,99Z","/FFF7B9 E9C15D B48D52","5A4527",1.3);
                Part("M362,100 L385,82 389,117Z","FFF1B6 E8C271",null);
                Part("M442,78 L490,88 512,118 485,138 425,104Z","/FCE6A4 E7BD68 A27A37","524125");
                Part("M425,106 L477,136 463,154 419,135Z","/FFEFAA F6D980 AA844B","5E4729",1);
                Etch("M199,10 L288,31 353,49 M358,50 L392,55 438,79 M444,80 L483,89","FFFECC",2.1);
                Etch("M315,74 L359,96 M385,78 L416,102 M429,105 L478,133","FFFEBA",1.6);
                Etch("M324,54 L378,74 M379,75 L363,95 M421,107 L417,132 M440,81 L424,103","71572F",1.8);
                Etch("M326,52 L378,72 M382,78 L365,98 M439,80 L422,100","FFF9CD",1.4);
                Part("M419,113 L428,120 435,137Z","926F33",null);
            }
            void Crest()
            {
                // Forehead spine, deep-set camera and its internal reflection.
                Part("M472,113 L487,42 511,11 609,11 633,42 648,113 624,138 496,138Z","465364 192130 0E131F","19202D",2);
                Both(()=>{
                    Part("M465,90 L481,39 509,15 519,16 511,79 501,103Z",">687584 E0E5EE F3F4F7 B3BECE","394556",1.5);
                    Part("M466,87 L484,41 505,21 490,69Z","/F4F5F8 BAC5D4",null);
                    Part("M473,85 L494,46 504,41 493,82Z","374559 212735","8898AA",.8);
                    Part("M477,81 L482,72 502,60 501,70Z","9FA8B4 3D495C",null);
                    Etch("M468,87 L482,41 504,21","FFFFFF",1.5);
                    Rivet(484,58,3.5);
                });
                Part("M488,105 L496,41 511,9 609,9 624,41 632,105 615,130 505,130Z","/FDFFFF E0E8F2 9EACBF",Edge,2);
                Part("M498,44 L511,11 609,11 622,44 620,95 500,95Z","F9FBFF D5DFEB AABACC",null);
                Part("M498,45 L511,11 609,11 615,19 511,19Z","FFFFFF EAF3FE",null);
                Part("M500,91 L507,32 519,24 601,24 613,32 620,91 609,110 511,110Z","1F2737 090F1D 454F62","2A374D",2);
                Part("M509,82 L514,37 523,31 H597 L606,37 611,82Z","040A14 152934 1C4255","6A7688");
                Part("M515,78 L520,42 525,38 H595 L600,42 605,78Z","141F2F 074866 037487 61F8ED 134F63","041124",2);
                Part("M517,71 L521,43 526,39 H571 L539,72Z","6084F6FB 174FF4EE 0A73FBF5",null);
                Etch("M519,70 H601 M521,66 H599","29FDEC",1.2);
                Etch("M523,44 L526,41 H573","ABFDFF",1.4);
                Etch("M520,74 H603","0CBCBF",1);
                Part("M486,95 L502,82 532,75 H588 L618,82 634,95 663,143 659,168 587,205 576,231 H544 L533,205 461,168 457,143Z",
                    ">748397 BCC7D6 E4E8F0 F4F6F7 E1E6EC A3AFBF 647388","364256",1.6);
                Part("M486,98 L503,83 532,76 560,82 570,122 533,132 464,136Z","/FAFCFF E9EEF4 DFE4EB",null);
                Part("M560,82 L588,76 615,83 632,98 656,136 585,130 560,124Z","/CAD4DD AEBBC8 8595A7",null);
                Part("M488,96 L502,82 530,76 H590 L618,82 632,96 588,85 H532Z","FFFFFF E8EBEF B3BECC",null);
                Part("M501,101 L523,91 H597 L618,101 632,124 615,133 H505 L488,124Z","/FFFFFF E7EAF0 C6CFDC",null);
                Etch("M487,99 L503,84 532,77 H588 L617,84 632,99","FFFFFF",2.3);
                Etch("M519,85 L499,99 485,125 M601,85 L621,99 635,125","8193A8",.9);
                Part("M460,149 L462,139 479,130 641,130 658,139 660,149 657,168 589,202 574,230 H546 L531,202 463,168Z",
                    "D7E1EE ADBACC C8D4E5 9EABB9",null);
                Part("M488,176 L518,177 547,201 553,231 544,227 528,200Z","/EAF1F6 C2CCD9 808D9F",null);
                Part("M632,176 L602,177 573,201 567,231 576,227 592,200Z","/A6B6C9 8C97AD 465268",null);
                Part("M515,174 L560,171 605,174 573,202 H547Z","/FBFFFF EBEFF3 B3BFCE",null);
                Part("M547,202 H573 L570,229 H550Z","D7E0EA C6D2DF A9B7C6",null);
                Part("M544,227 L576,227 570,239 H550Z","7B8798 596576 212C3D",null);
                Etch("M492,177 L532,202 545,227 552,237 M518,177 L548,201 H572","F6FDFF",1.2);
                Both(() => {
                    Etch("M508,117 L515,103 521,100","8797A5",1.2);
                    Etch("M510,117 L517,103 521,101","FFFFFF",1);
                    Rivet(494,120,2.6);
                });
                Recess(458,134,204,41,7,"677387 C0CCDB DDE6EE FFFFFF","A3B6C8",1.3);
                Recess(462,138,196,33,4,"171D28 2C3948 475661","141A25",1.5);
                Recess(466,142,188,25,2,"070E15 10202A 0B2029","030811",1.5);
                Etch("M466,169 H654","A2B2C1",1);
                Etch("M466,140 H654","205565",1);
            }
        }
    }
}
