using System;
using System.Drawing;
using System.Windows.Forms;

namespace VaumisDevLauncher
{
    // Preserve native Button semantics and keyboard access; paint only the visual surface.
    internal sealed class WorkspaceButton : Button
    {
        internal bool Dark=true;
        protected override void OnEnabledChanged(EventArgs e){base.OnEnabledChanged(e);Invalidate();}
        protected override void OnPaint(PaintEventArgs e)
        {
            if(SystemInformation.HighContrast){base.OnPaint(e);return;}
            Color bg=Enabled?BackColor:Dark?Color.FromArgb(43,46,50):Color.FromArgb(225,221,213);
            Color fg=Enabled?ForeColor:Dark?Color.FromArgb(157,166,176):Color.FromArgb(108,112,116);
            Color border=Enabled?FlatAppearance.BorderColor:Dark?Color.FromArgb(65,70,76):Color.FromArgb(194,190,182);
            using(var brush=new SolidBrush(bg))e.Graphics.FillRectangle(brush,ClientRectangle);
            if(FlatAppearance.BorderSize>0&&Width>1&&Height>1)
                using(var pen=new Pen(border))e.Graphics.DrawRectangle(pen,0,0,Width-1,Height-1);
            Rectangle text=Rectangle.Inflate(ClientRectangle,-8,-2);
            TextFormatFlags flags=TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix;
            flags|=TextAlign==ContentAlignment.MiddleLeft?TextFormatFlags.Left:TextAlign==ContentAlignment.MiddleRight?TextFormatFlags.Right:TextFormatFlags.HorizontalCenter;
            if(RightToLeft==RightToLeft.Yes)flags|=TextFormatFlags.RightToLeft;
            TextRenderer.DrawText(e.Graphics,Text,Font,text,fg,flags);
            if(Focused&&ShowFocusCues&&Width>8&&Height>8)ControlPaint.DrawFocusRectangle(e.Graphics,Rectangle.Inflate(ClientRectangle,-4,-4),fg,bg);
        }
    }
    internal sealed class WorkspaceCombo : ComboBox
    {
        internal bool Dark=true;
        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            // The drop-down remains the native accessible list; paint only its closed arrow.
            if(m.Msg!=0x000F||!Dark||SystemInformation.HighContrast||!IsHandleCreated||Width<24||Height<10)return;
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
        internal WorkspaceProgress(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);AccessibleRole=AccessibleRole.ProgressBar;}
        protected override void OnPaint(PaintEventArgs e)
        {
            Color bg=SystemInformation.HighContrast?SystemColors.Control:BackColor;
            Color fill=SystemInformation.HighContrast?SystemColors.Highlight:ForeColor;
            using(var brush=new SolidBrush(bg))e.Graphics.FillRectangle(brush,ClientRectangle);
            int size=Maximum>Minimum?Math.Max(0,Math.Min(Width,(int)((long)Width*(Value-Minimum)/(Maximum-Minimum)))):0;
            using(var brush=new SolidBrush(fill))e.Graphics.FillRectangle(brush,RightToLeft==RightToLeft.Yes?Width-size:0,0,size,Height);
        }
    }
}
