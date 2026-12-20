using System.Drawing.Drawing2D;

// A value bar with a draggable thumb, or a read-only signal meter.
sealed class StrengthBar : Control
{
    readonly bool meter;
    int level;
    [System.ComponentModel.DefaultValue(25)]
    public int Maximum {get; init;}=25;
    [System.ComponentModel.DefaultValue(0)]
    public int Value
    {
        get=>level;
        set
        {
            int next=Math.Clamp(value,0,Maximum);
            if(next==level) return;
            level=next;
            Invalidate();
            ValueChanged?.Invoke(this,EventArgs.Empty);
        }
    }
    public event EventHandler ValueChanged;
    public StrengthBar(bool meter=false)
    {
        this.meter=meter;
        DoubleBuffered=true;
        ResizeRedraw=true;
        TabStop=!meter;
        Cursor=meter?Cursors.Default:Cursors.Hand;
        AccessibleRole=meter?AccessibleRole.ProgressBar:AccessibleRole.Slider;
    }
    int PadSize=>Math.Max(6,Height/4);
    void Seek(int x)=>Value=(int)Math.Round((x-PadSize)*(double)Maximum/Math.Max(1,Width-2*PadSize));
    protected override void OnMouseDown(MouseEventArgs e)
    {
        if(meter || e.Button!=MouseButtons.Left) return;
        Focus();
        Capture=true;
        Seek(e.X);
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        if(!meter && Capture && e.Button==MouseButtons.Left) Seek(e.X);
    }
    protected override bool IsInputKey(Keys key)=>key is Keys.Left or Keys.Right or Keys.Up or Keys.Down or Keys.Home or Keys.End || base.IsInputKey(key);
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if(meter) return;
        Value=e.KeyCode switch {
            Keys.Home=>0, Keys.End=>Maximum, Keys.Left or Keys.Down=>Value-1,
            Keys.Right or Keys.Up=>Value+1, _=>Value};
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g=e.Graphics;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        int pad=meter?0:PadSize, y=Height/2, w=Width-2*pad;
        int length=(int)Math.Round((double)Value*w/Maximum);
        using var active=new SolidBrush(Color.FromArgb(64,219,198));
        using var track=new SolidBrush(Color.FromArgb(55,76,98));
        int h=meter?Height:Math.Max(4,Height/6);
        g.FillRectangle(track,pad,y-h/2,w,h);
        g.FillRectangle(active,pad,y-h/2,length,h);
        if(meter) return;
        int r=pad-1;
        g.FillEllipse(active,pad+length-r,y-r,2*r,2*r);
        g.FillEllipse(Brushes.White,pad+length-r/2,y-r/2,r,r);
        if(Focused) ControlPaint.DrawFocusRectangle(g,ClientRectangle);
    }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
}
