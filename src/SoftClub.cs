using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Media.Media3D;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ShapePath = System.Windows.Shapes.Path;

namespace Dropwave
{
    public sealed partial class MainView
    {
        bool IsGundam => prefs.Housing == "Gundam";
        double HalfWidth => IsWide ? 680 : 368;
        double HalfHeight => IsWide ? 300 : 252;
        static BitmapSource SeriesBitmap(string skin,string asset) => ClubBitmap(asset,skin);
        readonly List<Action> restoreClub = new();

        static BitmapSource ClubBitmap(string asset,string skin="SoftClub")
        {
            using var stream = typeof(MainView).Assembly.GetManifestResourceStream(skin+"." + asset + ".png")
                ?? throw new InvalidOperationException("Missing artwork for "+skin+": " + asset);
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.StreamSource = stream;
            image.EndInit();
            image.Freeze();
            return image;
        }

        internal void OpenSoftClub()
        {
            if (!IsGundam) ApplyCase("Gundam");
        }

        // The two Blender meshes and the live LCDs rotate together. The original
        // controls stay at their native screen positions for input and accessibility.
        const double Lens = 3000;
        readonly AxisAngleRotation3D pitch = new(new Vector3D(1,0,0),0);
        readonly AxisAngleRotation3D yaw = new(new Vector3D(0,1,0),0);
        readonly System.Windows.Threading.DispatcherTimer watchCursor = new() {
            Interval = TimeSpan.FromMilliseconds(25)
        };
        readonly Stopwatch response = new();
        TimeSpan? lastPresentation;
        Point looking, target;
        Vector velocity;
        bool following, wired;
        Viewport3D model;
        [StructLayout(LayoutKind.Sequential)] struct CursorPoint { public int X, Y; }
        [DllImport("user32.dll")] static extern bool GetCursorPos(out CursorPoint p);

        // Blender's front camera is orthographic. Place its projected points on
        // their original rays, preserving the front silhouette under perspective.
        static Point3D Unproject(double x, double y, double z)
        {
            double k = 1 - z/Lens;
            return new Point3D(x*k,y*k,z);
        }

        GeometryModel3D LoadPart(string name)
        {
            using var r = new BinaryReader(typeof(MainView).Assembly.GetManifestResourceStream((IsGundam?"SoftClub":prefs.Housing)+"." + name + ".bin"));
            var pivot = new Vector3D(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
            int count=r.ReadInt32(), indices=r.ReadInt32();
            var pos = new Point3DCollection(count);
            var uv = new PointCollection(count);
            var tris = new Int32Collection(indices);
            for (int i=0;i<count;i++)
            {
                pos.Add(Unproject(r.ReadSingle()-pivot.X,r.ReadSingle()-pivot.Y,r.ReadSingle()-pivot.Z));
                uv.Add(new Point(r.ReadSingle(),r.ReadSingle()));
            }
            for (int i=0;i<indices;i++) tris.Add(r.ReadInt32());
            var mesh = new MeshGeometry3D { Positions=pos,TextureCoordinates=uv,TriangleIndices=tris };
            mesh.Freeze();
            if(!IsGundam) ReadCoating(r,mesh);
            var atlas = new ImageBrush(IsGundam ? LightTexture(name+"-atlas") :
                prefs.Housing=="Pixie" ? SeriesTexture("body-atlas") : Get<Image>("Housing").Source) { Stretch=Stretch.Fill };
            // Absolute UVs keep the mesh's unused texture margins out of the image.
            atlas.ViewportUnits=BrushMappingMode.Absolute;
            atlas.Viewport=new Rect(0,0,1,1);
            return new GeometryModel3D(mesh,new DiffuseMaterial(atlas));
        }

        GeometryModel3D ControlsPlane(double left, double right, double top=184, double bottom=515, double z=56)
        {
            var bounds = new Rect(left,top,right-left,bottom-top);
            var brush = new VisualBrush(Element("Instruments")) {
                ViewboxUnits=BrushMappingMode.Absolute, Viewbox=bounds, AutoLayoutContent=false,
                Stretch=Stretch.Fill
            };
            RenderOptions.SetCachingHint(brush,CachingHint.Cache);
            var quad = new MeshGeometry3D {
                Positions=new Point3DCollection {
                    Unproject(left-HalfWidth,HalfHeight-top,z), Unproject(left-HalfWidth,HalfHeight-bottom,z),
                    Unproject(right-HalfWidth,HalfHeight-bottom,z), Unproject(right-HalfWidth,HalfHeight-top,z) },
                TextureCoordinates=new PointCollection {new Point(0,0),new Point(0,1),new Point(1,1),new Point(1,0)},
                TriangleIndices=new Int32Collection {0,1,2,0,2,3}
            };
            quad.Freeze();
            return new GeometryModel3D(quad,new DiffuseMaterial(brush));
        }

        void EnableModel()
        {
            model=Get<Viewport3D>("SoftModel");
            model.Camera=new PerspectiveCamera(new Point3D(0,0,Lens),new Vector3D(0,0,-1),
                new Vector3D(0,1,0), 360*Math.Atan(HalfWidth/Lens)/Math.PI) {
                NearPlaneDistance=1500,FarPlaneDistance=4500
            };
            var pose = new Transform3DGroup();
            pose.Children.Add(new RotateTransform3D(pitch));
            pose.Children.Add(new RotateTransform3D(yaw));
            var parts = new Model3DGroup();
            parts.Children.Add(new AmbientLight(Colors.White));
            if (IsGundam)
            {
                parts.Children.Add(LoadPart("wings"));
                parts.Children.Add(LoadPart("head"));
            }
            else
            {
                parts.Children.Add(LoadPart("body"));
                parts.Children.Add(highlights);
            }
            if (IsWide)
            {
                parts.Children.Add(ControlsPlane(77,470,184,515,IsGundam ? 56 : 65));
                parts.Children.Add(ControlsPlane(890,1283,184,515,IsGundam ? 56 : 65));
                if (!IsGundam) parts.Children.Add(ControlsPlane(503,857,145,420,prefs.Housing=="Vortex" ? 150 : 136));
            }
            else parts.Children.Add(ControlsPlane(100,636,9,483,68));
            model.Children.Add(new ModelVisual3D { Content=parts,Transform=pose });
            ShowTilt(IsGundam);
            model.Visibility=Visibility.Visible;
        }

        // At rest use the same front bake directly. Thin details such as the
        // chain stay crisp at non-integer desktop scales.
        void ShowTilt(bool turn)
        {
            Element("Deck").Opacity=turn ? 0 : 1;
            model.Opacity=turn ? 1 : 0;
        }

        void Aim(Point p)
        {
            if (model==null) return;
            // Keep the entire interactive rectangle still. Smoothstep makes
            // velocity continuous even if the pointer crosses the edge slowly.
            double x=p.X-HalfWidth, y=p.Y-HalfHeight;
            double dx=Math.Max(0,Math.Abs(x)-HalfWidth), dy=Math.Max(0,Math.Abs(y)-HalfHeight);
            double t=Math.Min(1,Math.Sqrt(dx*dx+dy*dy)/165);
            double blend=t*t*(3-2*t);
            double Unit(double v)=>Math.Max(-1,Math.Min(1,v));
            target=new Point(5.2*blend*Unit(x/(HalfWidth+40)),3.8*blend*Unit(y/(HalfHeight+95)));
            if (following || target==looking) return;
            ShowTilt(true);
            following=true;
            response.Restart();
            CompositionTarget.Rendering+=Follow;
        }

        void ReadPointer()
        {
            if (!Window.IsLoaded || !Window.IsVisible || Window.WindowState==WindowState.Minimized) return;
            if (GetCursorPos(out var p))
                Aim(Element("Shell").PointFromScreen(new Point(p.X,p.Y)));
        }

        void Follow(object sender, EventArgs e)
        {
            // Poll only at compositor ticks during a turn. A new target preserves
            // velocity, including when direction reverses in the middle of a frame.
            if (watchCursor.IsEnabled) ReadPointer();
            // Advance by the compositor's intended presentation times. WPF
            // can issue more than one layout pass for the same display frame.
            double dt=response.Elapsed.TotalSeconds;
            if (e is RenderingEventArgs frame)
            {
                if (frame.RenderingTime==lastPresentation) return;
                if (lastPresentation.HasValue)
                    dt=(frame.RenderingTime-lastPresentation.Value).TotalSeconds;
                lastPresentation=frame.RenderingTime;
            }
            response.Restart();
            if(dt>0) AdvanceTilt(Math.Min(.05,dt));
        }

        void AdvanceTilt(double dt)
        {
            // Exact critically damped spring, independent of display refresh rate.
            const double rate=20;
            var delta=looking-target;
            var j=velocity+delta*rate;
            double decay=Math.Exp(-rate*dt);
            looking=target+(delta+j*dt)*decay;
            velocity=(velocity-j*(rate*dt))*decay;
            if ((target-looking).LengthSquared<.000001 && velocity.LengthSquared<.0004)
            {
                looking=target;
                velocity=new Vector();
                StopFollowing();
                if (!IsGundam && looking==new Point() && model!=null) ShowTilt(false);
            }
            pitch.Angle=looking.Y;
            yaw.Angle=looking.X;
            LightTurn();
        }

        void StopFollowing()
        {
            if (following) CompositionTarget.Rendering-=Follow;
            response.Stop();
            lastPresentation=null;
            following=false;
        }

        void DisableModel()
        {
            watchCursor.Stop();
            StopFollowing();
            looking=target=new Point();
            velocity=new Vector();
            pitch.Angle=yaw.Angle=0;
            highlights=null; metalCoat=null; reflectionAngle=null;
            if (model==null) return;
            model.Visibility=Visibility.Collapsed;
            model.Children.Clear();
            model=null;
            Element("Deck").Opacity=1;
        }

        void WatchWindow()
        {
            if (model==null) return;
            if (Window.IsVisible && Window.WindowState!=WindowState.Minimized) watchCursor.Start();
            else { watchCursor.Stop(); StopFollowing(); velocity=new Vector(); }
        }

        void EnableHead()
        {
            if (!wired)
            {
                wired=true;
                watchCursor.Tick+=(_,__)=>{ if (!following) ReadPointer(); };
                Window.IsVisibleChanged+=(_,__)=>WatchWindow();
                Window.StateChanged+=(_,__)=>WatchWindow();
                Window.Closed+=(_,__)=>DisableModel();
                Button("SoftReturn").Click += (_, __) => Page("Form");
                Button("SoftSkins").Click += (_, __) => Page("Gallery");
                Button("SoftColour").Click += (_, __) => Page("ColourMenu");
            }
            if (IsGundam)
            {
                if(SystemParameters.ClientAreaAnimation) Get<Image>("SoftHead").Source=ClubBitmap("head-3-2");
                else
                {
                    Get<Image>("Housing").Source=LightTexture("plate");
                    Get<Image>("SoftHead").Source=LightTexture("head-3-2");
                }
            }
            else
            {
                Get<Image>("Housing").Source=SeriesTexture();
                Override(Element("Housing"), UIElement.EffectProperty,null);
            }
            Get<Image>("SoftVideo").Source = IsGundam ? ClubBitmap("video") : SeriesBitmap(prefs.Housing,"video");
            if(IsWide) Place("SoftVideo",126,442,322,60);
            else Place("SoftVideo",118,220,310,54);
            Show("SoftHead",IsGundam);
            Show("SoftVideo",prefs.IsVideo);
            Show("SoftDetails",IsWide);
            if (SystemParameters.ClientAreaAnimation) { EnableModel(); WatchWindow(); }
        }

        // Reset only layout and style overrides. The original form, events, bindings
        // and current values are shared by all skins.
        void Override(FrameworkElement el, DependencyProperty key, object value)
        {
            var old = el.ReadLocalValue(key);
            restoreClub.Add(() => {
                if (old == DependencyProperty.UnsetValue) el.ClearValue(key);
                else el.SetValue(key, old);
            });
            el.SetValue(key,value);
        }

        void ClearClubLayout()
        {
            if (restoreClub.Count == 0) return;
            ClosePicker(false);
            CloseLights();
            clubLights.Clear();
            DisableModel();
            foreach (var name in new[]{"SoftHead","SoftVideo","SoftDetails","SoftActions"}) Show(name,false);
            Show("ClubDocks",false);
            Label("HistoryText").Text="HISTORY";
            Get<Image>("SoftHead").Source = null;

            for (int i=restoreClub.Count-1;i>=0;i--) restoreClub[i]();
            restoreClub.Clear();
            foreach (var name in new[]{"Link","Hint","Download"})
                Element(name).SetResourceReference(Control.ForegroundProperty,"Ink");
            Get<TextBox>("Link").SetResourceReference(TextBox.CaretBrushProperty,"Ink");
            Place("MediaLabel",39,190);
        }

        ImageSource SeriesTexture(string asset="plate")
        {
            var source=asset=="plate" ? (BitmapSource)CaseImage(prefs.Housing) : SeriesBitmap(prefs.Housing,asset);
            if (!IsWide) return source;
            var map=new ClubLightMap(source,null,prefs.Housing);
            map.Set(ActualColour(prefs.Skin));
            clubLights.Add(map);
            return map.Texture;
        }

        void FitPocket()
        {
            EnableHead();
            foreach (var name in new[]{"Audio","Video","Download","History","Settings"})
            {
                var control=Get<Control>(name);
                Override(control,Control.TemplateProperty,Window.FindResource("ClubButton"));
                Override(control,Control.FontFamilyProperty,new FontFamily("Segoe UI"));
                Override(control,Control.FontWeightProperty,FontWeights.Bold);
                Override(control,Control.ForegroundProperty,Brush("KeyText"));
            }
            foreach(var name in new[]{"Audio","Video"})
                Override(Element(name),FrameworkElement.WidthProperty,144d);
            Override(Radio("Video"),FrameworkElement.MarginProperty,new Thickness(10,0,0,0));
            Place("ModeRow",124,225,298,44);
            EnableDock();
            UpdatePocketKeys();
        }

        void UpdatePocketKeys()
        {
            if(Window==null || (IsWide && prefs.Housing!="Pixie")) return;
            var dark=SkinArt.Paint(prefs.Housing=="Plum"?"#203003":prefs.Housing=="Pixie"?"#302008":"#062753");
            Radio("Audio").Foreground=prefs.IsVideo ? Brush("KeyText") : dark;
            Radio("Video").Foreground=prefs.IsVideo ? dark : Brush("KeyText");
            Button("Download").Foreground=dark;
        }

        void FitClub()
        {
            EnableHead();
            var paper = SkinArt.Paint("#EFF2FF");
            Show("ClubDocks",true);
            var sans = new FontFamily("Segoe UI");
            // Focus remains functional for editing and shortcuts. Only the native
            // keyboard navigation adorner is used; clicks leave no highlight.
            var navigation=Window.FindResource("ClubNav");
            foreach(var name in new[]{"Audio","Video","Download","History","Skins","Colours","Settings","Close","Minimize",
                "Clear","Paste","Choose","OpenFolder","Format","Quality","Length","Link","ClipStart","ClipEnd","Hex",
                "UseColour","Update","Forget","Another","Reveal","PlayFile","Retry","Cancel","AutoReveal","Remember"})
                Override(Element(name),FrameworkElement.FocusVisualStyleProperty,navigation);
            Set("Colours",FrameworkElement.ToolTipProperty,"Lighting colour (Ctrl+B)");
            void Set(string name, DependencyProperty key, object value) => Override(Element(name),key,value);
            void Size(string name, double w, double h)
            {
                Set(name, FrameworkElement.WidthProperty,w);
                Set(name, FrameworkElement.HeightProperty,h);
            }
            foreach (var name in new[]{"Audio","Video","Download","History","Skins","Colours","Settings","Close","Minimize","Clear","Paste","Choose","OpenFolder"})
            {
                var control = Get<Control>(name);
                bool key=name is "Audio" or "Video" or "Download";
                bool action=name is "Paste" or "Choose";
                Override(control,Control.TemplateProperty,Window.FindResource(name=="Colours"?"ClubColour":action?"DockAction":"ClubButton"));
                Override(control,Control.FontFamilyProperty,sans);
                Override(control,Control.FontWeightProperty,key?FontWeights.ExtraBold:FontWeights.SemiBold);
                Override(control,Control.FontSizeProperty,name=="Download"?18d:key?17d:action?14d:16d);
                if (name=="Download") control.Foreground = paper;
                else Override(control,Control.ForegroundProperty,action ? SkinArt.Paint("#18191F") : paper);
            }

            // VI's display centres and the physical key centres are independent.
            Place("Personalise",351,222,80,32);
            Size("Skins",32,32); Size("Colours",32,32);
            Set("Skins",FrameworkElement.MarginProperty,new Thickness(12,0,0,0));
            Place("Minimize",1167,222,32,32);
            Place("Close",1209,222,32,32);
            Place("Settings",1031,221,36,34);
            Set("HistoryText",TextBlock.FontSizeProperty,16d);
            Set("FolderText",FrameworkElement.WidthProperty,192d);
            Set("HistoryText",TextBlock.FontWeightProperty,FontWeights.SemiBold);
            var historyIcon = Get<ShapePath>("HistoryShape");
            historyIcon.SetResourceReference(ShapePath.StrokeProperty,"Mint");
            restoreClub.Add(()=>historyIcon.ClearValue(ShapePath.StrokeProperty));
            var historySymbol = (Viewbox)((StackPanel)Button("History").Content).Children[0];
            var layersSymbol = (Viewbox)Button("Skins").Content;
            foreach(var symbol in new[]{historySymbol,layersSymbol})
            {
                Override(symbol,FrameworkElement.WidthProperty,19d);
                Override(symbol,FrameworkElement.HeightProperty,19d);
            }
            Override((ShapePath)Button("Minimize").Content,ShapePath.DataProperty,Geometry.Parse("M3.5,10 H16.5"));
            Override((ShapePath)Button("Close").Content,ShapePath.DataProperty,Geometry.Parse("M4.5,4.5 L15.5,15.5 M15.5,4.5 L4.5,15.5"));
            var wave = (ShapePath)((StackPanel)Radio("Audio").Content).Children[0];
            Override(wave,ShapePath.DataProperty,Geometry.Parse("M3,7.5 V12.5 M6.5,4 V16 M10,2.5 V17.5 M13.5,5 V15 M17,7.5 V12.5"));
            var play = (ShapePath)((StackPanel)Radio("Video").Content).Children[0];
            Override(play,ShapePath.DataProperty,Geometry.Parse("M4,2.5 L16,10 4,17.5 Z"));
            Override(play,ShapePath.FillProperty,paper);
            if(prefs.Housing=="Pixie") play.SetBinding(ShapePath.FillProperty,new System.Windows.Data.Binding("Foreground"){Source=Radio("Video")});
            Override(play,ShapePath.StrokeProperty,null);
            Show("MediaLabel",false);
            Place("UrlBox",114,270,318,51);
            var url = Get<Border>("UrlBox");
            url.Background=Brush("DockGlass");
            Set("UrlBox",Border.BorderThicknessProperty,new Thickness(1));
            Set("UrlBox",Border.BorderBrushProperty,Brush("DockRim"));
            Set("UrlBox",Border.CornerRadiusProperty,new CornerRadius(14));
            Set("LinkText",FrameworkElement.MarginProperty,new Thickness(10,0,6,0));
            ((ShapePath)Get<Viewbox>("LinkGlyph").Child).Stroke=paper;
            restoreClub.Add(()=> ((ShapePath)Get<Viewbox>("LinkGlyph").Child).SetResourceReference(ShapePath.StrokeProperty,"Ink"));
            Set("PasteGlyph",UIElement.VisibilityProperty,Visibility.Collapsed);
            Override((TextBlock)((StackPanel)Button("Paste").Content).Children[1],TextBlock.TextProperty,"Paste");
            Set("Choose",ContentControl.ContentProperty,"Change");
            foreach (var name in new[]{"Link","Hint","Location"})
            {
                Set(name,Control.FontFamilyProperty,sans);
                Set(name,Control.FontSizeProperty,name=="Link"?15d:16d);
                Set(name,Control.FontWeightProperty,FontWeights.Medium);
                if(name!="Location") Element(name).SetValue(Control.ForegroundProperty,paper);
            }
            Label("Hint").Text="Paste a link";
            Set("Hint",UIElement.OpacityProperty,.88);
            Get<TextBox>("Link").CaretBrush = paper;
            Set("Link",TextBox.SelectionBrushProperty,SkinArt.Paint("#8563BF"));
            Size("Paste",75,35); Size("Clear",35,35);
            foreach (var name in new[]{"Paste","Clear","Choose"})
                Set(name,FrameworkElement.MarginProperty,new Thickness(0,0,5,0));
            Place("ModeRow",147,451,280,42);
            Size("Audio",128,42);Size("Video",128,42);
            Set("Video",FrameworkElement.MarginProperty,new Thickness(22,0,0,0));
            Place("Download",955,450,238,44);
            Override((FrameworkElement)Button("Download").Content,FrameworkElement.MarginProperty,new Thickness(9,0,9,0));
            // The dark lower lip is below the centre of the raised face. Align the
            // visible capitals and each symbol independently of the font line box.
            void CentreLegend(ContentControl key, double x, double iconY)
            {
                var legend=(StackPanel)key.Content;
                Override((FrameworkElement)legend.Children[0],UIElement.RenderTransformProperty,new TranslateTransform(x,iconY));
                Override((FrameworkElement)legend.Children[1],UIElement.RenderTransformProperty,new TranslateTransform(x,-3));
            }
            CentreLegend(Radio("Audio"),-1,-1);
            CentreLegend(Radio("Video"),-2,-1);
            CentreLegend(Button("Download"),-1,-2);
            foreach(var name in new[]{"Busy","Result","Error"}) Place(name,908,439,352,66);
            Place("FormatBox",122,346,149);
            Place("QualityBox",275,346,149);
            foreach(var name in new[]{"Format","Length","Quality"})
            {
                var tab=Get<ComboBox>(name);
                Override(tab,Control.TemplateProperty,Window.FindResource(name=="Length"?"DockLength":"ClubCombo"));
                Override(tab,Control.FontFamilyProperty,sans);
                Override(tab,Control.FontWeightProperty,FontWeights.SemiBold);
                Override(tab,Control.FontSizeProperty,name=="Length"?15d:16d);
                Override(tab,FrameworkElement.HeightProperty,name=="Length"?56d:39d);
                if(name=="Length") continue;
                Override(Get<StackPanel>(name+"Box"),Panel.ZIndexProperty,2);
                Override(tab,FrameworkElement.TagProperty,null);
            }
            foreach(var name in new[]{"FormatBox","QualityBox","LengthBox","FolderBox"})
                Override((FrameworkElement)Get<StackPanel>(name).Children[0],UIElement.VisibilityProperty,Visibility.Collapsed);
            Set("FolderInset",Border.BackgroundProperty,url.Background);
            Set("FolderInset",Border.BorderBrushProperty,url.BorderBrush);
            Set("FolderInset",Border.CornerRadiusProperty,new CornerRadius(14));
            Set("FolderInset",Border.BorderThicknessProperty,new Thickness(1));
            Set("FolderInset",FrameworkElement.HeightProperty,51d);
            Set("FolderText",FrameworkElement.MarginProperty,new Thickness(0));
            Set("OpenFolder",FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Left);
            Set("ClipGlass",UIElement.VisibilityProperty,Visibility.Collapsed);
            var clip = Element("ClipPanel").Resources;
            clip["Ink"]=paper;
            var columns=Get<Grid>("ClipPanel").ColumnDefinitions;
            columns[0].Width=columns[2].Width=new GridLength(142);
            columns[1].Width=new GridLength(34);
            Set("FolderBox",UIElement.RenderTransformProperty,new TranslateTransform());
            Set("ClipPanel",UIElement.RenderTransformProperty,new TranslateTransform());
            restoreClub.Add(()=>{
                clip.Remove("Ink");
                columns[0].Width=columns[2].Width=new GridLength(131);
                columns[1].Width=new GridLength(33);
                clubCompact=null;
                Fade(Element("ClipPanel"),1,0);
            });
            foreach(var field in new[]{"ClipStart","ClipEnd"})
            {
                Set(field,Control.TemplateProperty,Window.FindResource("ClubTime"));
                Set(field,TextBox.SelectionBrushProperty,SkinArt.Paint("#8563BF"));
                Set(field,Control.FontFamilyProperty,new FontFamily("Consolas"));
                Set(field,FrameworkElement.HeightProperty,32d);
                Set(field,FrameworkElement.MarginProperty,new Thickness(0));
                Set(field,Control.FontSizeProperty,16d);
            }
            Size("Choose",85,35);Size("OpenFolder",209,35);
            Set("Location",TextBlock.ForegroundProperty,paper);
            Set("ArchiveMark",FrameworkElement.LayoutTransformProperty,new ScaleTransform(.84,.84));
            EnableDock();
            FitClubMenus();
            UpdatePocketKeys();
        }

        bool? clubCompact;
        void ArrangeClubClip(bool compact)
        {
            Place("LengthBox",926,337,318);
            Element("Length").Width=318;
            Place("FolderBox",926,compact?257:270,318);
            Element("FolderInset").Height=compact?36:51;
            Button("Choose").Height=compact?28:35;
            Button("OpenFolder").Height=compact?30:35;
            Place("ClipPanel",926,299,318,32);
            if(clubCompact.HasValue && compact!=clubCompact && InMain && Element("FolderBox").IsVisible)
            {
                // Keep the folder label on its old baseline, then settle it above the editors.
                var offset=(TranslateTransform)Element("FolderBox").RenderTransform;
                double from=offset.Y+(compact?20.5:-20.5);
                Move(offset,TranslateTransform.YProperty,from,0);
                Move(offset,TranslateTransform.YProperty,0,compact?SwitchTime:CloseTime);
                if(compact)
                {
                    var fields=Element("ClipPanel");
                    var rise=(TranslateTransform)fields.RenderTransform;
                    Move(rise,TranslateTransform.YProperty,4,0);
                    Move(rise,TranslateTransform.YProperty,0,SwitchTime);
                    Fade(fields,0,0);
                    Fade(fields,1,SwitchTime);
                }
            }
            clubCompact=compact;
        }

        void ArrangeClubMenu(bool open)
        {
            Show("MenuBed",false);Show("WingBed",false);
            Show("Wordmark",false);Show("SoftMain",!open);
            Show("SoftActions",open);
            Place("History",922,221,105,34);
            Label("HistoryText").Text=open?"Back":"History";
            if(open) ClosePicker(false);
            if (!open) return;
            Place("PageTitle",116,229,234);
            foreach(var name in new[]{"Gallery","Options","Recents"})
                Place(name,109,277,1144,120);
            if (Element("Gallery").Visibility==Visibility.Visible)
            {
                Place("Skin"+cases[0],5,0,318,54);
                for (int i=1;i<=2;i++) Place("Skin"+cases[i],5+162*(i-1),60,156,54);
                for (int i=3;i<5;i++) Place("Skin"+cases[i],817,60*(i-3),318,54);
            }
            Place("Toggles",6,-4,318);
            foreach(var name in new[]{"AutoReveal","Remember"}) Element(name).Height=59;
            Place("EngineBox",821,1,313,114);
            Button("Update").Margin=new Thickness(0);
            Button("Update").HorizontalAlignment=HorizontalAlignment.Right;
            Place("HistoryCount",14,4);
            Place("Forget",171,-2,139,32);
            Show("ArchiveMark",true);
            Place("ArchiveMark",51,35,260);
            Place("HistoryScroll",823,0,314,117);
            Place("Empty",875,23,200);
        }
    }
}
