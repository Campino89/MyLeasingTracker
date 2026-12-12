using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using MyLeasingTracker.Models;

namespace MyLeasingTracker.Controls;
public sealed class MileageChartControl : FrameworkElement
{
    public static readonly DependencyProperty PointsProperty = DependencyProperty.Register(nameof(Points), typeof(IReadOnlyList<MileageChartPoint>), typeof(MileageChartControl), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
    public IReadOnlyList<MileageChartPoint>? Points { get => (IReadOnlyList<MileageChartPoint>?)GetValue(PointsProperty); set => SetValue(PointsProperty, value); }
    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        var culture = CultureInfo.GetCultureInfo("de-DE");
        var gray = new SolidColorBrush(Color.FromRgb(170,170,170));
        var green = new SolidColorBrush(Color.FromRgb(118,198,154));
        var red = new SolidColorBrush(Color.FromRgb(214,43,54));
        void Label(string text, double x, double y) => dc.DrawText(new FormattedText(text,culture,FlowDirection.LeftToRight,new Typeface("Segoe UI"),11,gray,VisualTreeHelper.GetDpi(this).PixelsPerDip),new Point(x,y));
        if (Points is not { Count: > 0 } points) { Label("Noch keine Messungen vorhanden.",8,8); return; }
        if (ActualWidth < 150 || ActualHeight < 100) return;
        double left=65, top=12, width=ActualWidth-left-20, height=ActualHeight-top-35;
        var first=points.Min(p=>p.Date); var last=points.Max(p=>p.Date);
        double days=Math.Max(1,(last-first).TotalDays);
        double max=Math.Max(1,points.Max(p=>Math.Max(p.ActualKm,p.TargetKm)));
        Point Position(MileageChartPoint p,double km) => new(left+(p.Date-first).TotalDays/days*width,top+height-km/max*height);
        var grid=new Pen(gray,0.4);
        for(int i=0;i<=4;i++) { double y=top+height*i/4; dc.DrawLine(grid,new Point(left,y),new Point(left+width,y)); Label((max*(4-i)/4).ToString("N0",culture),0,y-7); }
        void Series(Func<MileageChartPoint,double> select, Brush brush,bool dashed)
        {
            var pen=new Pen(brush,2); if(dashed) pen.DashStyle=DashStyles.Dash;
            Point? previous=null;
            foreach(var p in points) { var current=Position(p,select(p)); if(previous is Point prev) dc.DrawLine(pen,prev,current); dc.DrawEllipse(brush,null,current,3,3); previous=current; }
        }
        Series(p=>p.TargetKm,red,true); Series(p=>p.ActualKm,green,false);
        Label(first.ToString("dd.MM.yy",culture),left,top+height+8);
        if(last!=first) Label(last.ToString("dd.MM.yy",culture),Math.Max(left,ActualWidth-65),top+height+8);
    }
}
