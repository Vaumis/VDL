using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace VaumisDevLauncher
{
    // Shared light-only appearance tokens. No client/network state is owned here.
    internal static class WorkspaceLight
    {
        internal static readonly Color Canvas=Color.FromArgb(245,242,235),Rail=Color.FromArgb(231,226,216),
            Card=Color.FromArgb(255,253,248),Field=Color.FromArgb(250,248,242),Border=Color.FromArgb(201,196,185),FieldBorder=Color.FromArgb(140,145,139),
            Ink=Color.FromArgb(38,52,56),Muted=Color.FromArgb(82,96,98),Accent=Color.FromArgb(18,109,112),
            Selected=Color.FromArgb(221,239,235),Success=Color.FromArgb(30,104,61),SuccessSurface=Color.FromArgb(224,241,226),
            Warning=Color.FromArgb(126,79,14),WarningSurface=Color.FromArgb(251,239,207),Error=Color.FromArgb(155,43,43),
            ErrorSurface=Color.FromArgb(250,229,224),Disabled=Color.FromArgb(235,231,222);
    }
    // Preserve native Button semantics and keyboard access; paint only the visual surface.
    // Keep native checkbox semantics, but paint both states with the launcher palette.
    internal sealed class WorkspaceCheckBox : CheckBox
    {
        internal bool Dark=true;
        internal WorkspaceCheckBox()
        {
            SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint,true);
        }
        protected override void OnCheckedChanged(EventArgs e){base.OnCheckedChanged(e);Invalidate();}
        protected override void OnEnabledChanged(EventArgs e){base.OnEnabledChanged(e);Invalidate();}
        protected override void OnPaint(PaintEventArgs e)
        {
            var g=e.Graphics;
            g.Clear(BackColor);
            bool rtl=RightToLeft==RightToLeft.Yes, hc=SystemInformation.HighContrast;
            int size=Math.Max(11,(int)Math.Round(13*g.DpiX/96)),gap=Math.Max(4,(int)Math.Round(5*g.DpiX/96));
            int edge=2;
            var glyph=new Rectangle(rtl?Width-size-edge:edge,Math.Max(1,(Height-size)/2),size,size);
            Color ink=Enabled?ForeColor:hc?SystemColors.GrayText:Dark?Color.FromArgb(167,175,185):Color.FromArgb(91,101,108);
            Color accent=hc?SystemColors.Highlight:Dark?Color.FromArgb(110,203,201):Color.FromArgb(17,109,117);
            Color outline=Checked&&Enabled?accent:ink;
            using(var border=new Pen(outline))
            {
                g.DrawRectangle(border,glyph);
                if(Checked)
                {
                    using(var mark=new Pen(outline,Math.Max(1,g.DpiX/64)))
                    {
                        g.DrawLines(mark,new[]{new Point(glyph.X+size/5,glyph.Y+size/2),new Point(glyph.X+size*2/5,glyph.Y+size*7/10),new Point(glyph.X+size*4/5,glyph.Y+size/4)});
                    }
                }
            }
            int skip=size+gap+edge;
            Rectangle label=new Rectangle(rtl?0:skip,0,Math.Max(1,Width-skip),Height);
            var flags=TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPadding|(rtl?TextFormatFlags.RightToLeft|TextFormatFlags.Right:TextFormatFlags.Left);
            if(!ShowKeyboardCues)flags|=TextFormatFlags.HidePrefix;
            TextRenderer.DrawText(g,Text,Font,label,ink,flags);
            if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,ClientRectangle,ink,BackColor);
        }
    }

    internal sealed class WorkspaceButton : Button
    {
        internal bool Dark=true;
        internal string Glyph="",Provider="",StatusTone="";
        internal bool SelectedClient;
        private bool hover,pressed;
        internal static GraphicsPath Rounded(Rectangle r,int radius)
        {
            int d=Math.Max(2,Math.Min(radius*2,Math.Min(r.Width,r.Height)));
            var p=new GraphicsPath();
            p.AddArc(r.X,r.Y,d,d,180,90);p.AddArc(r.Right-d,r.Y,d,d,270,90);
            p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.X,r.Bottom-d,d,d,90,90);p.CloseFigure();
            return p;
        }
        private void DrawGlyph(Graphics g,Rectangle r,Color color)
        {
            if(String.IsNullOrEmpty(Glyph))return;
            var old=g.Save();
            try
            {
                g.TranslateTransform(r.X,r.Y);g.ScaleTransform(r.Width/20f,r.Height/20f);
                using(var p=new Pen(color,1.55f){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round})
                {
                    if(Glyph=="Home"){g.DrawLines(p,new[]{new Point(2,9),new Point(10,2),new Point(18,9)});g.DrawLines(p,new[]{new Point(4,8),new Point(4,18),new Point(16,18),new Point(16,8)});g.DrawRectangle(p,8,12,4,6);}
                    else if(Glyph=="Connection"){g.DrawArc(p,1,2,18,14,220,100);g.DrawArc(p,4,7,12,9,220,100);g.DrawEllipse(p,9,15,2,2);}
                    else if(Glyph=="Clients"){using(var frame=Rounded(new Rectangle(2,4,16,12),2))g.DrawPath(p,frame);g.DrawLines(p,new[]{new Point(5,8),new Point(8,10),new Point(5,12)});g.DrawLine(p,10,12,15,12);}
                    else if(Glyph=="Settings"){g.DrawEllipse(p,4,4,12,12);g.DrawEllipse(p,8,8,4,4);for(int i=0;i<8;i++){double t=i*Math.PI/4;g.DrawLine(p,(float)(10+6*Math.Cos(t)),(float)(10+6*Math.Sin(t)),(float)(10+9*Math.Cos(t)),(float)(10+9*Math.Sin(t)));}}
                    else if(Glyph=="Launch"){g.DrawLines(p,new[]{new Point(5,3),new Point(16,10),new Point(5,17),new Point(5,3)});}
                    else if(Glyph=="Theme"){g.DrawEllipse(p,6,6,8,8);for(int i=0;i<8;i++){double t=i*Math.PI/4;g.DrawLine(p,(float)(10+6*Math.Cos(t)),(float)(10+6*Math.Sin(t)),(float)(10+9*Math.Cos(t)),(float)(10+9*Math.Sin(t)));}}
                    else if(Glyph=="OpenBot")
                    {
                        using(var frame=Rounded(new Rectangle(2,5,16,12),4))g.DrawPath(p,frame);
                        g.DrawLine(p,10,2,10,5);g.DrawLine(p,7,10,7,12);g.DrawLine(p,13,10,13,12);
                    }
                    else if(Glyph=="Claude"){g.DrawLine(p,3,10,17,10);g.DrawLine(p,10,3,10,17);g.DrawLine(p,5,5,15,15);g.DrawLine(p,15,5,5,15);}
                    else if(Glyph=="Check"){g.DrawLines(p,new[]{new Point(3,10),new Point(8,15),new Point(17,5)});}
                    else if(Glyph=="Plug"){g.DrawLine(p,7,2,7,7);g.DrawLine(p,13,2,13,7);g.DrawLines(p,new[]{new Point(4,7),new Point(16,7),new Point(16,11),new Point(10,15),new Point(4,11),new Point(4,7)});g.DrawLine(p,10,15,10,19);}
                    else if(Glyph=="Error"||Glyph=="Cancel"){g.DrawEllipse(p,2,2,16,16);if(Glyph=="Error"){g.DrawLine(p,6,6,14,14);g.DrawLine(p,14,6,6,14);}else g.DrawLine(p,5,15,15,5);}
                    else if(Glyph=="Warning"){g.DrawLines(p,new[]{new Point(10,2),new Point(18,17),new Point(2,17),new Point(10,2)});g.DrawLine(p,10,7,10,11);g.DrawLine(p,10,14,10,14);}
                    else if(Glyph=="Download"){g.DrawLine(p,10,2,10,13);g.DrawLines(p,new[]{new Point(5,8),new Point(10,13),new Point(15,8)});g.DrawLines(p,new[]{new Point(3,14),new Point(3,18),new Point(17,18),new Point(17,14)});}
                }
            }
            finally{g.Restore(old);}
        }
        protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hover=true;Invalidate();}
        protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hover=false;pressed=false;Invalidate();}
        protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);if(e.Button==MouseButtons.Left){pressed=true;Invalidate();}}
        protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);pressed=false;Invalidate();}
        protected override void OnMouseCaptureChanged(EventArgs e){base.OnMouseCaptureChanged(e);if(!Capture){pressed=false;Invalidate();}}
        protected override void OnEnabledChanged(EventArgs e){base.OnEnabledChanged(e);hover=false;pressed=false;Invalidate();}
        public override Size GetPreferredSize(Size proposedSize)
        {
            Size native=base.GetPreferredSize(proposedSize);
            Size measured=TextRenderer.MeasureText(Text,Font);
            return new Size(Math.Max(native.Width,measured.Width+Padding.Horizontal+20+(String.IsNullOrEmpty(Glyph)?0:26)),Math.Max(native.Height,measured.Height+Padding.Vertical+12));
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            if(SystemInformation.HighContrast&&String.IsNullOrEmpty(Provider)){base.OnPaint(e);return;}
            // A disabled action cannot be invoked, but its last verified result remains visible.
            bool liveStatus=(StatusTone=="busy"||StatusTone=="success"||StatusTone=="warning"||StatusTone=="error")&&!SystemInformation.HighContrast;
            Color bg=Enabled||liveStatus?BackColor:Dark?Color.FromArgb(43,46,50):WorkspaceLight.Disabled;
            if(Enabled&&(hover||pressed))bg=pressed?ControlPaint.Dark(bg,0.15f):Dark?ControlPaint.Light(bg,0.12f):ControlPaint.Dark(bg,0.06f);
            Color fg=Enabled||liveStatus?ForeColor:Dark?Color.FromArgb(157,166,176):Color.FromArgb(108,112,116);
            Color border=Enabled||liveStatus?FlatAppearance.BorderColor:Dark?Color.FromArgb(65,70,76):WorkspaceLight.Border;
            if(Width<4||Height<4)return;
            if(!String.IsNullOrEmpty(Provider)){PaintClient(e,bg,fg,border);return;}
            e.Graphics.Clear(Parent==null?BackColor:Parent.BackColor);
            e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
            using(var path=Rounded(new Rectangle(1,1,Width-3,Height-3),(int)Math.Round(10*e.Graphics.DpiX/96f)))
            {
                using(Brush brush=!Dark&&!SystemInformation.HighContrast&&Enabled? (Brush)new LinearGradientBrush(ClientRectangle,ControlPaint.Light(bg,0.07f),bg,90f):new SolidBrush(bg))e.Graphics.FillPath(brush,path);
                if(FlatAppearance.BorderSize>0)using(var pen=new Pen(border))e.Graphics.DrawPath(pen,path);
            }
            bool rtl=RightToLeft==RightToLeft.Yes;
            if(Object.Equals(Tag,"nav-active"))
            {
                using(var mark=new SolidBrush(Dark?Color.FromArgb(86,198,199):Color.FromArgb(17,109,117)))e.Graphics.FillRectangle(mark,rtl?Width-4:1,7,3,Math.Max(1,Height-14));
            }
            Rectangle text=Rectangle.Inflate(ClientRectangle,-12,-2);
            if(!String.IsNullOrEmpty(StatusTone))
            {
                Color dot=StatusTone=="success"?(Dark?Color.FromArgb(137,207,166):Color.FromArgb(31,113,67)):StatusTone=="warning"?(Dark?Color.FromArgb(242,192,115):Color.FromArgb(133,79,16)):StatusTone=="error"?(Dark?Color.FromArgb(255,154,151):Color.FromArgb(160,39,39)):StatusTone=="busy"?(Dark?Color.FromArgb(110,203,201):Color.FromArgb(17,109,117)):(Dark?Color.FromArgb(134,143,153):Color.FromArgb(110,116,122));
                using(var brush=new SolidBrush(dot))e.Graphics.FillEllipse(brush,rtl?11:Width-20,(Height-8)/2,8,8);
                if(rtl)text.X+=16;text.Width=Math.Max(0,text.Width-16);
            }
            if(!String.IsNullOrEmpty(Glyph))
            {
                DrawGlyph(e.Graphics,new Rectangle(rtl?Width-30:12,(Height-18)/2,18,18),fg);
                if(!rtl)text.X+=25;text.Width=Math.Max(0,text.Width-25);
            }
            TextFormatFlags flags=TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix;
            flags|=TextAlign==ContentAlignment.MiddleLeft?TextFormatFlags.Left:TextAlign==ContentAlignment.MiddleRight?TextFormatFlags.Right:TextFormatFlags.HorizontalCenter;
            if(RightToLeft==RightToLeft.Yes)flags|=TextFormatFlags.RightToLeft;
            TextRenderer.DrawText(e.Graphics,Text,Font,text,fg,flags);
            if(Focused&&ShowFocusCues&&Width>8&&Height>8)ControlPaint.DrawFocusRectangle(e.Graphics,Rectangle.Inflate(ClientRectangle,-4,-4),fg,bg);
        }
        // One symmetric content axis for all provider cards, independent of reading direction.
        internal static Rectangle[] ClientLayout(Size size,float scale,int titleHeight,int providerHeight,bool rtl)
        {
            int inset=Math.Max(4,(int)Math.Round(12*scale));
            int icon=Math.Max(1,Math.Min((int)Math.Round(28*scale),size.Width-2*inset));
            int gap=Math.Max(2,(int)Math.Round(5*scale)),smallGap=Math.Max(1,(int)Math.Round(2*scale));
            int title=Math.Max(1,titleHeight),provider=Math.Max(1,providerHeight);
            int total=icon+gap+title+smallGap+provider;
            int top=Math.Max(1,(size.Height-total)/2);
            int width=Math.Max(1,size.Width-2*inset);
            int marker=Math.Max(8,(int)Math.Round(14*scale));
            return new[]{
                new Rectangle((size.Width-icon)/2,top,icon,icon),
                new Rectangle(inset,top+icon+gap,width,title),
                new Rectangle(inset,top+icon+gap+title+smallGap,width,provider),
                new Rectangle(rtl?inset:size.Width-inset-marker,inset,marker,marker)
            };
        }
        private void PaintClient(PaintEventArgs e,Color bg,Color fg,Color border)
        {
            bool hc=SystemInformation.HighContrast;
            bool rtl=RightToLeft==RightToLeft.Yes;
            float scale=e.Graphics.DpiX/96f;
            int unit=Math.Max(1,(int)Math.Round(scale));

            Color accent=hc?SystemColors.Highlight:Dark?Color.FromArgb(110,203,201):Color.FromArgb(17,109,117);
            if(SelectedClient&&Enabled){bg=hc?SystemColors.Highlight:Dark?Color.FromArgb(37,54,57):WorkspaceLight.Selected;border=accent;}
            if(hc){fg=SelectedClient&&Enabled?SystemColors.HighlightText:SystemColors.ControlText;bg=SelectedClient&&Enabled?SystemColors.Highlight:SystemColors.Control;}
            e.Graphics.Clear(Parent==null?BackColor:Parent.BackColor);e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
            using(var path=Rounded(new Rectangle(1,1,Width-3,Height-3),(int)Math.Round(14*scale)))
            {
                using(Brush brush=!Dark&&!SystemInformation.HighContrast&&Enabled? (Brush)new LinearGradientBrush(ClientRectangle,ControlPaint.Light(bg,0.07f),bg,90f):new SolidBrush(bg))e.Graphics.FillPath(brush,path);
                using(var pen=new Pen(border,SelectedClient?2f:1f))e.Graphics.DrawPath(pen,path);
            }
            Color glyph=hc?fg:Glyph=="OpenBot"?(Dark?Color.FromArgb(201,165,240):Color.FromArgb(118,68,167)):Glyph=="Claude"?(Dark?Color.FromArgb(226,168,139):Color.FromArgb(153,81,49)):accent;
            using(var secondary=new Font("Segoe UI",9F))
            {
                Rectangle[] layout=ClientLayout(ClientSize,scale,Font.Height+2*unit,secondary.Height+2*unit,rtl);
                // GDI+ geometry uses pixel centers (0..Width-1), unlike integer rectangle extents.
                // Match the actual painted card border axis, including its half-pixel inset.
                GraphicsState glyphState=e.Graphics.Save();
                try
                {
                    float dx=(Width-1)/2f-(layout[0].Left+layout[0].Width/2f);
                    e.Graphics.TranslateTransform(dx,0);
                    DrawGlyph(e.Graphics,layout[0],glyph);
                }
                finally{e.Graphics.Restore(glyphState);}
                Rectangle marker=layout[3];
                using(var p=new Pen(hc?fg:SelectedClient?accent:border,1.5f))e.Graphics.DrawEllipse(p,marker);
                if(SelectedClient)using(var b=new SolidBrush(hc?fg:accent))e.Graphics.FillEllipse(b,Rectangle.Inflate(marker,-3*unit,-3*unit));
                var flags=TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter;
                TextRenderer.DrawText(e.Graphics,Text,Font,layout[1],fg,flags);
                TextRenderer.DrawText(e.Graphics,Provider,secondary,layout[2],hc?fg:Dark?Color.FromArgb(168,180,185):Color.FromArgb(86,99,104),flags);
            }
            if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(e.Graphics,Rectangle.Inflate(ClientRectangle,-5,-5),fg,bg);
        }
    }
    // Managed scroll rail: no private Windows theme APIs or changes to OS preferences.
    internal sealed class WorkspaceScrollRail : Control
    {
        internal bool Dark=true;
        private int value,maximum,pageSize=1,dragOrigin,dragValue;
        private bool dragging;
        internal event Action<int> ScrollRequested;
        internal WorkspaceScrollRail()
        {
            SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw|ControlStyles.Selectable,true);
            AccessibleRole=AccessibleRole.ScrollBar;AccessibleName="Page scroll";TabStop=true;
        }
        internal void Configure(int offset,int range,int page)
        {
            maximum=Math.Max(0,range);value=Math.Max(0,Math.Min(maximum,offset));pageSize=Math.Max(1,page);
            Enabled=maximum>0;Invalidate();
        }
        private Rectangle Thumb()
        {
            int track=Math.Max(1,Height-8),length=Math.Min(track,Math.Max(28,(int)Math.Round(track*pageSize/(double)(pageSize+(long)maximum))));
            int y=4+(maximum==0?0:(int)Math.Round((track-length)*value/(double)maximum));
            return new Rectangle(Math.Min(3,Math.Max(0,Width-1)),y,Math.Max(1,Width-6),length);
        }
        private void Request(int offset)
        {
            offset=Math.Max(0,Math.Min(maximum,offset));
            if(ScrollRequested!=null)ScrollRequested(offset);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Color track=SystemInformation.HighContrast?SystemColors.Control:Dark?Color.FromArgb(29,32,36):WorkspaceLight.Rail;
            Color thumb=SystemInformation.HighContrast?SystemColors.Highlight:Dark?Color.FromArgb(122,135,148):Color.FromArgb(118,112,104);
            e.Graphics.Clear(track);
            if(maximum>0)using(var brush=new SolidBrush(thumb))e.Graphics.FillRectangle(brush,Thumb());
            if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(e.Graphics,ClientRectangle);
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);if(e.Button!=MouseButtons.Left||maximum<=0)return;Focus();
            Rectangle thumb=Thumb();
            if(thumb.Contains(e.Location)){dragging=true;dragOrigin=e.Y;dragValue=value;Capture=true;}
            else Request(value+(e.Y<thumb.Top?-pageSize:pageSize));
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);if(!dragging)return;
            int span=Math.Max(1,Height-8-Thumb().Height);
            Request((int)Math.Max(0,Math.Min(maximum,dragValue+(e.Y-dragOrigin)*(double)maximum/span)));
        }
        protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);dragging=false;Capture=false;}
        protected override void OnMouseCaptureChanged(EventArgs e){base.OnMouseCaptureChanged(e);if(!Capture)dragging=false;}
        protected override bool IsInputKey(Keys keyData)
        {
            switch(keyData&Keys.KeyCode){case Keys.Up:case Keys.Down:case Keys.PageUp:case Keys.PageDown:case Keys.Home:case Keys.End:return true;default:return base.IsInputKey(keyData);}
        }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            switch(e.KeyCode){case Keys.Up:Request(value-36);break;case Keys.Down:Request(value+36);break;case Keys.PageUp:Request(value-pageSize);break;case Keys.PageDown:Request(value+pageSize);break;case Keys.Home:Request(0);break;case Keys.End:Request(maximum);break;default:return;}
            e.Handled=true;e.SuppressKeyPress=true;
        }
    }
    // A clipped, centered content viewport with a stable gutter in both directions.
    internal sealed class WorkspacePage : Panel
    {
        private TableLayoutPanel content;
        private readonly Panel viewport;
        private readonly WorkspaceScrollRail rail;
        private bool arranging;
        internal bool PersistentRail{get;private set;}
        internal void SetPersistentRail(bool value)
        {if(PersistentRail==value)return;PersistentRail=value;PerformLayout();}
        private int offset,range;
        internal WorkspacePage()
        {
            AutoScroll=false;DoubleBuffered=true;
            viewport=new Panel{AutoScroll=false,TabStop=false,Margin=new Padding(0)};
            rail=new WorkspaceScrollRail{Visible=false};
            Controls.Add(viewport);Controls.Add(rail);
            rail.ScrollRequested+=SetOffset;
            viewport.MouseWheel+=Wheel;
            rail.MouseWheel+=Wheel;
        }
        internal void Attach(TableLayoutPanel grid)
        {
            content=grid;grid.Dock=DockStyle.None;grid.Anchor=AnchorStyles.Top|AnchorStyles.Left;
            viewport.Controls.Add(grid);grid.SizeChanged+=delegate{if(!arranging)PerformLayout();};
            grid.MouseWheel+=Wheel;WatchFocus(grid);PerformLayout();
        }
        private void WatchFocus(Control control)
        {
            control.GotFocus+=delegate{Reveal(control);};
            control.ControlAdded+=delegate(object sender,ControlEventArgs e){WatchFocus(e.Control);};
            foreach(Control child in control.Controls)WatchFocus(child);
        }
        private void Reveal(Control control)
        {
            if(arranging||range==0||!viewport.IsHandleCreated||!control.IsHandleCreated||control==content||!control.Focused)return;
            Rectangle bounds=viewport.RectangleToClient(control.RectangleToScreen(control.ClientRectangle));
            if(bounds.Top<0)SetOffset(offset+bounds.Top);
            else if(bounds.Bottom>viewport.Height)SetOffset(offset+bounds.Bottom-viewport.Height);
        }
        private void Wheel(object sender,MouseEventArgs e)
        {
            if(range==0)return;
            var handled=e as HandledMouseEventArgs;if(handled!=null&&handled.Handled)return;
            int lines=SystemInformation.MouseWheelScrollLines;
            int amount=lines<0?viewport.Height:Math.Max(0,lines)*24;
            if(amount==0)return;
            SetOffset(offset-(int)Math.Round(e.Delta/120.0*amount));
            if(handled!=null)handled.Handled=true;
        }
        protected override void OnMouseWheel(MouseEventArgs e){Wheel(this,e);base.OnMouseWheel(e);}
        protected override void OnVisibleChanged(EventArgs e){base.OnVisibleChanged(e);if(Visible)PerformLayout();}
        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            if(arranging||content==null||viewport==null||rail==null||IsDisposed)return;
            arranging=true;
            try
            {
                float scale=1f;
                if(IsHandleCreated)using(Graphics g=CreateGraphics())scale=g.DpiX/96f;
                int cap=(int)Math.Round(820*scale);
                int gutter=Math.Max(12,SystemInformation.VerticalScrollBarWidth);
                bool rtl=RightToLeft==RightToLeft.Yes;
                viewport.Bounds=new Rectangle(rtl?gutter:0,0,Math.Max(0,ClientSize.Width-gutter),ClientSize.Height);
                rail.Bounds=new Rectangle(rtl?0:Math.Max(0,ClientSize.Width-gutter),0,gutter,ClientSize.Height);
                int available=Math.Max(1,viewport.Width-Padding.Horizontal);
                int width=Math.Min(cap,available);
                if(content.MaximumSize.Width!=width)content.MaximumSize=new Size(width,0);
                if(content.MinimumSize.Width!=width)content.MinimumSize=new Size(width,0);
                if(content.Width!=width)content.Width=width;
                content.PerformLayout();
                int x=Padding.Left+Math.Max(0,(available-width)/2);
                range=Math.Max(0,content.Height+Padding.Vertical-viewport.Height);
                offset=Math.Max(0,Math.Min(range,offset));
                content.Location=new Point(x,Padding.Top-offset);
                rail.Visible=range>0||PersistentRail;rail.Configure(offset,range,viewport.Height);
            }
            finally{arranging=false;}
        }
        internal void SetOffset(int requested)
        {
            offset=Math.Max(0,Math.Min(range,requested));
            if(content!=null)content.Top=Padding.Top-offset;
            rail.Configure(offset,range,viewport.Height);
        }
        internal int ScrollOffset{get{return offset;}}
        internal int ScrollRange{get{return range;}}
        internal bool ScrollRailVisible{get{return rail.Visible;}}
        internal int ContentWidth{get{return content==null?0:content.Width;}}
    }
    // Keep native RichEdit selection, copying and keyboard navigation. The
    // adjacent managed rail uses the documented RichEdit scroll-position API.
    internal sealed class WorkspaceLog : RichTextBox
    {
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        private struct ScrollPoint { internal int X,Y; }
        [System.Runtime.InteropServices.DllImport("user32.dll",CharSet=System.Runtime.InteropServices.CharSet.Auto)]
        private static extern IntPtr SendMessage(IntPtr hwnd,int message,IntPtr parameter,ref ScrollPoint point);
        internal event Action ScrollPositionChanged;
        internal WorkspaceLog(){ScrollBars=RichTextBoxScrollBars.None;ReadOnly=true;WordWrap=true;}
        internal int ScrollOffset
        {
            get
            {
                if(!IsHandleCreated)return 0;
                var point=new ScrollPoint();
                SendMessage(Handle,0x04DD,IntPtr.Zero,ref point);
                return Math.Max(0,point.Y);
            }
        }
        internal int ScrollRange
        {
            get
            {
                if(!IsHandleCreated||TextLength==0)return 0;
                // Position of the final character is relative to the visible client.
                Point end=GetPositionFromCharIndex(TextLength);
                return Math.Max(0,ScrollOffset+end.Y+Font.Height+4-ClientSize.Height);
            }
        }
        internal void SetScrollOffset(int offset)
        {
            if(!IsHandleCreated)return;
            var point=new ScrollPoint{X=0,Y=Math.Max(0,Math.Min(ScrollRange,offset))};
            SendMessage(Handle,0x04DE,IntPtr.Zero,ref point);
            NotifyPosition();
        }
        private void NotifyPosition(){if(ScrollPositionChanged!=null)ScrollPositionChanged();}
        protected override void OnVScroll(EventArgs e){base.OnVScroll(e);NotifyPosition();}
        protected override void OnTextChanged(EventArgs e){base.OnTextChanged(e);NotifyPosition();}
        protected override void OnResize(EventArgs e){base.OnResize(e);NotifyPosition();}
        protected override void OnSelectionChanged(EventArgs e){base.OnSelectionChanged(e);NotifyPosition();}
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            int before=ScrollOffset;
            base.OnMouseWheel(e);
            if(ScrollOffset==before&&ScrollRange>0)
            {
                int lines=SystemInformation.MouseWheelScrollLines;
                int distance=lines<0?ClientSize.Height:Math.Max(0,lines)*Font.Height;
                SetScrollOffset(before-(int)Math.Round(e.Delta/120.0*distance));
            }
            NotifyPosition();
        }
    }
    // Antialiased surfaces share one geometry while preserving native hit areas.
    internal static class WorkspaceSurface
    {
        internal static void Paint(Graphics g,Rectangle area,Color outside,Color fill,Color border,int radius)
        {
            if(area.Width<3||area.Height<3)return;
            var state=g.Save();
            try
            {
                using(var background=new SolidBrush(outside))g.FillRectangle(background,area);
                g.SmoothingMode=SmoothingMode.AntiAlias;
                int rounded=Math.Max(2,(int)Math.Round(radius*g.DpiX/96f));
                using(var path=WorkspaceButton.Rounded(new Rectangle(area.X,area.Y,area.Width-1,area.Height-1),rounded))
                using(var brush=new SolidBrush(fill))
                using(var pen=new Pen(border))
                {g.FillPath(brush,path);g.DrawPath(pen,path);}
            }
            finally{g.Restore(state);}
        }
    }
    internal sealed class WorkspaceCard : TableLayoutPanel
    {
        internal bool Dark=true;
        internal WorkspaceCard(){DoubleBuffered=true;SetStyle(ControlStyles.ResizeRedraw,true);}
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            if(SystemInformation.HighContrast||Width<3||Height<3){base.OnPaintBackground(e);return;}
            WorkspaceSurface.Paint(e.Graphics,ClientRectangle,Parent==null?BackColor:Parent.BackColor,BackColor,Dark?Color.FromArgb(57,62,68):WorkspaceLight.Border,16);
        }
    }
    // Native edit control inside a single themed field; no extra nested border.
    internal sealed class WorkspacePathField : Panel
    {
        private readonly TextBox edit;
        internal bool Dark=true;
        internal WorkspacePathField(TextBox value)
        {
            edit=value;SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
            TabStop=false;Height=36;MinimumSize=new Size(0,36);
            edit.BorderStyle=BorderStyle.None;edit.AutoSize=true;edit.Margin=new Padding(0);
            Controls.Add(edit);
            edit.GotFocus+=delegate{Invalidate();};edit.LostFocus+=delegate{Invalidate();};
        }
        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);if(edit==null)return;int inset=Math.Max(8,Font.Height/2);
            edit.SetBounds(inset,Math.Max(1,(ClientSize.Height-edit.PreferredHeight)/2),Math.Max(1,ClientSize.Width-inset*2),edit.PreferredHeight);
        }
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            if(SystemInformation.HighContrast||edit==null){base.OnPaintBackground(e);return;}
            Color border=edit.Focused?(Dark?Color.FromArgb(110,203,201):Color.FromArgb(17,109,117)):Dark?Color.FromArgb(75,81,87):WorkspaceLight.FieldBorder;
            WorkspaceSurface.Paint(e.Graphics,ClientRectangle,Parent==null?BackColor:Parent.BackColor,BackColor,border,9);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if(SystemInformation.HighContrast&&Width>2&&Height>2)using(var pen=new Pen(SystemColors.WindowText))e.Graphics.DrawRectangle(pen,0,0,Width-1,Height-1);
        }
    }
    internal sealed class WorkspaceCombo : ComboBox
    {
        internal bool Dark=true;
        internal bool StyledRoute;
        internal bool DisplayRtl;
        internal Func<string> DisplayText;
        internal static Rectangle RouteArrowBounds(Size size,int fontHeight)
        {
            int w=Math.Min(size.Width,Math.Max(26,fontHeight+10));
            return new Rectangle(size.Width-w,0,w,size.Height);
        }
        private void PaintRouteSurface(Graphics g)
        {
            Rectangle area=ClientRectangle;if(area.Width<24||area.Height<10)return;
            Color bg=BackColor,fg=Enabled?ForeColor:Dark?Color.FromArgb(150,160,169):Color.FromArgb(110,116,122);
            Color border=Focused?(Dark?Color.FromArgb(110,203,201):Color.FromArgb(17,109,117)):Dark?Color.FromArgb(78,82,88):WorkspaceLight.FieldBorder;
            Rectangle arrow=RouteArrowBounds(area.Size,Font.Height);
            WorkspaceSurface.Paint(g,area,Parent==null?bg:Parent.BackColor,bg,border,9);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            int x=arrow.Left+arrow.Width/2,y=area.Height/2;
            using(var p=new Pen(fg,1.5f){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round})
                g.DrawLines(p,new[]{new Point(x-4,y-2),new Point(x,y+2),new Point(x+4,y-2)});
            Rectangle text=new Rectangle(9,1,Math.Max(1,arrow.Left-18),Math.Max(1,area.Height-2));
            TextRenderer.DrawText(g,DisplayText==null?Text:DisplayText(),Font,text,fg,TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis|(DisplayRtl?TextFormatFlags.Right|TextFormatFlags.RightToLeft:TextFormatFlags.Left));
            if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(text,-2,-3),fg,bg);
        }
        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            // The drop-down remains the native accessible list; only the closed surface is themed.
            if(SystemInformation.HighContrast||!IsHandleCreated||Width<24||Height<10)return;
            if(StyledRoute&&(m.Msg==0x000F||m.Msg==0x0318))
            {
                // Draw both on screen and when Windows requests a client snapshot.
                if(m.Msg==0x0318){if(m.WParam!=IntPtr.Zero)using(Graphics g=Graphics.FromHdc(m.WParam))PaintRouteSurface(g);}
                else using(Graphics g=Graphics.FromHwnd(Handle))PaintRouteSurface(g);
                return;
            }
            if(m.Msg!=0x000F)return;
            if(!Dark)return;
            using(Graphics g=Graphics.FromHwnd(Handle))
            {
                int w=SystemInformation.VerticalScrollBarWidth;
                Rectangle r=new Rectangle(Width-w-2,2,w,Height-4);
                using(var brush=new SolidBrush(Color.FromArgb(51,55,60)))g.FillRectangle(brush,r);
                int x=r.Left+r.Width/2,y=r.Top+r.Height/2;
                using(var pen=new Pen(Color.FromArgb(207,214,220),1.5f))
                    g.DrawLines(pen,new[]{new Point(x-4,y-2),new Point(x,y+2),new Point(x+4,y-2)});
            }
        }
    }
    internal sealed class WorkspaceProgress : Control
    {
        internal int Minimum,Maximum=6,Value;
        internal bool Indeterminate;
        internal long AnimationMilliseconds;
        internal WorkspaceProgress(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);AccessibleRole=AccessibleRole.ProgressBar;}
        protected override void OnPaintBackground(PaintEventArgs e)
        {e.Graphics.Clear(Parent==null?SystemColors.Control:Parent.BackColor);}
        private static void PaintPill(Graphics g,Brush brush,int x,int y,int width,int height)
        {
            if(width<=0||height<=0)return;
            if(width<3||height<3){g.FillRectangle(brush,x,y,width,height);return;}
            using(var path=WorkspaceButton.Rounded(new Rectangle(x,y,width,height),height))g.FillPath(brush,path);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            if(Width<=0||Height<=0)return;
            bool contrast=SystemInformation.HighContrast,rtl=RightToLeft==RightToLeft.Yes;
            int available=Math.Max(0,Width-2);
            int height=Math.Min(Height,Math.Max(3,(int)Math.Round((contrast?6:4)*e.Graphics.DpiY/96f)));
            int y=(Height-height)/2;
            int span=Math.Max(1,Maximum-Minimum);
            int value=Math.Max(0,Math.Min(span,Value-Minimum));
            int width=Indeterminate?Math.Max(1,available/5):(int)Math.Round(available*value/(double)span);
            double phase=(AnimationMilliseconds%1800)/900.0;
            int x=Indeterminate?(int)Math.Round(Math.Max(0,available-width)*(phase<=1?phase:2-phase)):0;
            if(rtl)x=available-width-x;
            var state=e.Graphics.Save();
            try
            {
                e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
                using(var track=new SolidBrush(contrast?SystemColors.WindowText:BackColor))
                using(var fill=new SolidBrush(contrast?SystemColors.Highlight:ForeColor))
                {
                    PaintPill(e.Graphics,track,1,y,available,height);
                    PaintPill(e.Graphics,fill,1+x,y,width,height);
                }
            }
            finally{e.Graphics.Restore(state);}
        }
    }
}
