using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace Dropwave
{
    public sealed partial class MainView
    {
        // Keep options inside the tilted LCD instead of opening a desktop popup.
        // The shared ComboBoxes remain the source of truth for all three fields.
        ComboBox picker;
        int cursorRow = -1;
        bool dockWired;
        const int Feedback = 120, SwitchTime = 220, OpenTime = 300, CloseTime = 180;
        const double TabStep = 153, ClosedOffset = 115;

        // Sample the presented value before removing a clock. A reversal can start
        // anywhere along the track without snapping to either end.
        static DoubleAnimation Ease(double from, double to, int ms) =>
            new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(ms)) {
                EasingFunction = new CubicEase { EasingMode=EasingMode.EaseOut },
                FillBehavior = FillBehavior.Stop
            };

        static void Fade(UIElement part, double target, int ms)
        {
            double from=part.Opacity;
            part.BeginAnimation(UIElement.OpacityProperty,null);
            part.Opacity=target;
            if(ms>0 && SystemParameters.ClientAreaAnimation && Math.Abs(target-from)>.001)
                part.BeginAnimation(UIElement.OpacityProperty,Ease(from,target,ms));
        }

        static void Move(Animatable transform, DependencyProperty axis, double target, int ms)
        {
            double from=(double)transform.GetValue(axis);
            transform.BeginAnimation(axis,null);
            transform.SetValue(axis,target);
            if(ms>0 && SystemParameters.ClientAreaAnimation && Math.Abs(target-from)>.001)
                transform.BeginAnimation(axis,Ease(from,target,ms));
        }

        static void Slide(UIElement pill,double to,bool snap)
        {
            var offset=new TranslateTransform((pill.RenderTransform as TranslateTransform)?.X ?? 0,0);
            pill.RenderTransform=offset;
            Move(offset,TranslateTransform.XProperty,to,snap?0:SwitchTime);
        }

        void PaintTab(ComboBox tab, bool animate)
        {
            // Share the selector transform with the second impression of each label.
            // At mid-travel the ink changes *only* over white, including the icons.
            var pill=Element("PickerPill");
            var idle=(ContentPresenter)tab.Template.FindName("IdleLabel",tab);
            var ink=(ContentPresenter)tab.Template.FindName("InkLabel",tab);
            ink.Clip=new RectangleGeometry(new Rect(tab==format?0:-TabStep,0,149,39),11,11) {
                Transform=pill.RenderTransform
            };
            Fade(ink,picker==null?0:1,animate?Feedback:0);
            bool active=picker==tab;
            tab.Tag=active?"Active":null;
            foreach(var label in new[]{idle,ink})
            {
                label.ApplyTemplate();
                if(label.ContentTemplate.FindName("Caret",label) is not Path caret) continue;
                if(caret.RenderTransform is not ScaleTransform flip || flip.IsFrozen)
                    caret.RenderTransform=flip=new ScaleTransform();
                Move(flip,ScaleTransform.ScaleYProperty,active?-1:1,animate?160:0);
            }
        }

        void RevealDock(bool animate)
        {
            bool open=picker!=null;
            foreach(var name in new[]{"UrlBox","SoftBrand","Personalise"})
                Fade(Element(name),open?0:1,animate?Feedback:0);
            int duration=animate && SystemParameters.ClientAreaAnimation ? (open?OpenTime:CloseTime) : 0;
            // Size the actual rim to the reveal, keeping the bottom reflection
            // in view when the drawer is collapsed.
            var lid=Element("PickerLid");
            double from=lid.Height;
            lid.BeginAnimation(FrameworkElement.HeightProperty,null);
            lid.Height=open?171:171-ClosedOffset;
            if(duration>0 && from!=lid.Height)
                lid.BeginAnimation(FrameworkElement.HeightProperty,Ease(from,lid.Height,duration));
            var body=Element("PickerBody");
            if(body.Clip.IsFrozen) body.Clip=body.Clip.Clone();
            Move((TranslateTransform)body.Clip.Transform,TranslateTransform.YProperty,open?0:ClosedOffset,duration);
            Fade(Element("PickerPill"),open?1:0,animate?Feedback:0);
            Fade(Element("FileWash"),picker==format?1:0,animate?(open?SwitchTime:CloseTime):0);
            Fade(Element("RateWash"),picker==quality?1:0,animate?(open?SwitchTime:CloseTime):0);
            foreach(var tab in new[]{format,quality})
            {
                PaintTab(tab,animate);
                if(tab.Template.FindName("Sheen",tab) is Border sheen) Fade(sheen,0,animate?Feedback:0);
            }
        }

        void ReflectKey(Control control,bool over)
        {
            if(!control.IsLoaded || (!IsWide && control.Name is not ("Audio" or "Video" or "Download" or "Settings" or "History"))) return;
            if(control.Template.FindName("Sheen",control) is Border sheen)
                Fade(sheen,over && control!=picker?1:0,Feedback);
            if(control.Name is not ("Audio" or "Video" or "Download" or "SoftSkins" or "SoftColour" or "SoftReturn")) return;
            if(control.Template.FindName("Face",control) is not Viewbox face) return;
            var glow=face.Effect as System.Windows.Media.Effects.DropShadowEffect;
            if(glow==null)
            {
                if(!over)return;
                glow=new System.Windows.Media.Effects.DropShadowEffect { ShadowDepth=0, BlurRadius=8, Opacity=0 };
                face.Effect=glow;
            }
            glow.Color=ActualColour(prefs.Skin);
            Move(glow,System.Windows.Media.Effects.DropShadowEffect.OpacityProperty,over?1:0,Feedback);
        }

        void EnableDock()
        {
            var len=Get<ComboBox>("Length");
            void MoveSwitch(bool snap) {
                if(!IsWide) return;
                len.ApplyTemplate();
                if (len.Template.FindName("Switch",len) is Border mark)
                {
                    Slide(mark,len.SelectedIndex==1?TabStep:0,snap);
                    var ink=(UIElement)len.Template.FindName("SwitchInk",len);
                    ink.Clip=new RectangleGeometry(new Rect(0,0,149,39),11,11){Transform=mark.RenderTransform};
                }
            }
            MoveSwitch(true);
            if(dockWired) return;
            dockWired=true;
            len.SelectionChanged+=(_,__)=>MoveSwitch(false);
            len.PreviewMouseLeftButtonDown+=(_,e)=>{
                if(!IsWide)return;
                e.Handled=true;
                len.Focus();
                int index=e.GetPosition(len).X<len.ActualWidth/2?0:1;
                len.SelectedIndex=index;
                if(index==1 && clipStart.IsVisible) { clipStart.Focus(); clipStart.SelectAll(); }
            };
            // Drive the reflection on the keycaps and the LCD tabs with the same
            // interruptible fade. Press feedback stays immediate.
            foreach(string name in new[]{"Audio","Video","Download","History","Skins","Settings","Close","Minimize",
                "OpenFolder","Clear","SoftColour","SoftSkins","SoftReturn","Format","Quality"})
            {
                var control=Get<Control>(name);
                control.MouseEnter+=(_,__)=>ReflectKey(control,true);
                control.MouseLeave+=(_,__)=>ReflectKey(control,false);
            }
            foreach(string name in new[]{"Format","Quality"})
            {
                var tab=Get<ComboBox>(name);
                tab.PreviewMouseLeftButtonDown+=(_,e)=>{
                    if(!IsWide)return;
                    e.Handled=true;
                    if(tab==picker) ClosePicker(); else OpenPicker(tab);
                };
                tab.IsEnabledChanged+=(_,__)=>{ if(tab==picker&&!tab.IsEnabled) ClosePicker(false); };
                tab.PreviewMouseWheel+=(_,e)=>{
                    if(!IsWide)return;
                    e.Handled=true;
                    if(picker!=null) ScrollRows(e.Delta);
                };
            }
            Window.PreviewMouseDown+=(_,e)=>{
                if(lightsOpen && !Element("LightMenu").IsMouseOver &&
                   !Button("Colours").IsMouseOver && !Button("SoftColour").IsMouseOver) CloseLights();
                if(picker==null)return;
                var p=e.GetPosition(Element("ClubDocks"));
                if(p.X<0 || p.Y<6 || p.X>318 || p.Y>177) ClosePicker();
            };
            Window.Deactivated+=(_,__)=>{ ClosePicker(false); CloseLights(); };
            Element("PickerList").PreviewMouseWheel+=(_,e)=>{ScrollRows(e.Delta);e.Handled=true;};
        }

        void ScrollRows(int delta)
        {
            var scroll=Get<ScrollViewer>("PickerScroll");
            scroll.ScrollToVerticalOffset(scroll.VerticalOffset-Math.Sign(delta)*34);
        }

        static string DetailFor(string v) => v switch {
            "MP3" or "MP4"=>"Universal", "M4A"=>"AAC audio", "WAV"=>"Uncompressed",
            "FLAC"=>"Lossless", "Opus"=>"Compact", "MKV"=>"Matroska", "WebM"=>"Web video",
            "320 kbps"=>"Highest", "256 kbps"=>"High", "192 kbps"=>"Standard", "128 kbps"=>"Compact",
            "Best available"=>"Original resolution","Up to 4K"=>"2160p","Up to 1440p"=>"QHD",
            "Up to 1080p"=>"Full HD","Up to 720p"=>"HD","Up to 480p"=>"SD","Up to 360p"=>"Small file",
            _=>""
        };

        void SetRow(int index,bool scroll)
        {
            var panel=Get<StackPanel>("PickerItems");
            if(cursorRow==index)return;
            if(cursorRow>=0 && cursorRow<panel.Children.Count)
                Fade(((Grid)((Button)panel.Children[cursorRow]).Content).Children[0],0,Feedback);
            cursorRow=index;
            if(index<0)return;
            var b=(Button)panel.Children[index];
            Fade(((Grid)b.Content).Children[0],1,Feedback);
            if(scroll) b.BringIntoView();
        }

        void ChooseRow(int index)
        {
            if(picker==null || index<0 || index>=picker.Items.Count)return;
            var tab=picker;
            ClosePicker();
            tab.SelectedIndex=index;
            tab.Focus();
        }

        Button DockRow(ComboBox tab,int index)
        {
            var name=(string)tab.Items[index];
            bool current=tab.SelectedIndex==index;
            var row=new Grid { Background=Brushes.Transparent, Height=34 };
            var sheen=new Border{Background=Brush("DockHover"),CornerRadius=new CornerRadius(10),Opacity=0};
            row.Children.Add(sheen);
            var contents=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(9,0,28,0)};
            var data=(Geometry)Window.FindResource(tab==format?"DockFile":"DockSliders");
            var symbol=new Path { Data=data,Stroke=SkinArt.Paint("#EFF2FF"),StrokeThickness=1.6,Width=20,Height=20,
                StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round };
            contents.Children.Add(new Border { Background=SkinArt.Paint("#17FFFFFF"),CornerRadius=new CornerRadius(7),
                Width=25,Height=25,Child=new Viewbox { Width=16,Height=16,Child=symbol }});
            contents.Children.Add(new TextBlock{Text=name,FontFamily=new FontFamily("Segoe UI"),FontSize=14,
                VerticalAlignment=VerticalAlignment.Center,FontWeight=FontWeights.SemiBold,Foreground=Brushes.White,Margin=new Thickness(10,0,10,0)});
            contents.Children.Add(new TextBlock{Text=DetailFor(name),FontFamily=new FontFamily("Segoe UI"),FontSize=12,
                VerticalAlignment=VerticalAlignment.Center,FontWeight=FontWeights.Normal,Foreground=SkinArt.Paint("#CCD5E3")});
            row.Children.Add(contents);
            if(current)row.Children.Add(new Path{Data=Geometry.Parse("M1,6 L5,10 L13,2"),Stroke=Brushes.White,
                StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,
                StrokeThickness=1.9,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,13,0)});
            var b=new Button{Template=(ControlTemplate)Window.FindResource("DockRow"),Content=row,Focusable=false,
                Cursor=Cursors.Hand,Height=34};
            AutomationProperties.SetName(b,name+(current?", selected":""));
            b.Click+=(_,__)=>ChooseRow(index);
            b.MouseEnter+=(_,__)=>{if(picker==tab) SetRow(index,false);};
            b.MouseLeave+=(_,__)=>{if(cursorRow==index)SetRow(-1,false);};
            return b;
        }

        void OpenPicker(ComboBox tab)
        {
            if(!tab.IsEnabled || tab.Items.Count==0)return;
            CloseLights();
            if(tab==picker)return;
            bool switching=picker!=null || Element("PickerPill").Opacity>.12;
            picker=tab;
            tab.Focus();
            var items=Get<StackPanel>("PickerItems");
            cursorRow=-1;
            items.Children.Clear();
            tab.ApplyTemplate();
            for(int i=0;i<tab.Items.Count;i++) items.Children.Add(DockRow(tab,i));
            Show("PickerList",true);
            Element("PickerList").IsHitTestVisible=true;
            Get<ScrollViewer>("PickerScroll").ScrollToVerticalOffset(Math.Max(0,tab.SelectedIndex-1)*34);
            Slide(Element("PickerPill"),tab==format?0:TabStep,!switching);
            RevealDock(true);
            var list=Element("PickerList");
            int duration=switching?155:SwitchTime;
            var lift=new TranslateTransform(0,switching?3:6);
            items.RenderTransform=lift;
            Move(lift,TranslateTransform.YProperty,0,duration);
            // Do not blur the incoming text or change the scroll viewport.
            Fade(list,1,0);
            if(SystemParameters.ClientAreaAnimation)
            {
                var arrival=Ease(0,1,duration);
                if(!switching) arrival.EasingFunction=new QuadraticEase { EasingMode=EasingMode.EaseInOut };
                list.BeginAnimation(UIElement.OpacityProperty,arrival);
            }
        }

        void ClosePicker(bool animate=true)
        {
            if(picker==null)return;
            picker=null;
            cursorRow=-1;
            var list=Element("PickerList");
            list.IsHitTestVisible=false;
            Fade(list,0,animate?100:0);
            RevealDock(animate);
        }

        bool DockKey(KeyEventArgs e)
        {
            Key key=e.Key==Key.System?e.SystemKey:e.Key;
            if(lightsOpen && LightKey(key))return true;
            if(picker!=null)
            {
                int i=cursorRow<0?picker.SelectedIndex:cursorRow;
                switch(key)
                {
                    case Key.Up: SetRow(Math.Max(0,i-1),true);break;
                    case Key.Down: SetRow(Math.Min(picker.Items.Count-1,i+1),true);break;
                    case Key.Home:SetRow(0,true);break;
                    case Key.End:SetRow(picker.Items.Count-1,true);break;
                    case Key.Left:OpenPicker(format);break;
                    case Key.Right:OpenPicker(quality);break;
                    case Key.Space:case Key.Enter:ChooseRow(i);break;
                    case Key.Escape:case Key.F4:ClosePicker();break;
                    default:ClosePicker(false);return false;
                }
                return true;
            }
            if(Keyboard.FocusedElement is not ComboBox tab || !InMain || !tab.IsEnabled)return false;
            if(tab==length)
            {
                if(key is Key.Space or Key.Enter or Key.F4) length.SelectedIndex=1-length.SelectedIndex;
                else if(key is Key.Left or Key.Up or Key.Home) length.SelectedIndex=0;
                else if(key is Key.Right or Key.Down or Key.End) length.SelectedIndex=1;
                else return false;
                return true;
            }
            if((tab==format||tab==quality) && key is Key.Space or Key.Enter or Key.F4 or Key.Up or Key.Down)
            {
                OpenPicker(tab);
                SetRow(tab.SelectedIndex,true);
                return true;
            }
            return false;
        }
    }
}
