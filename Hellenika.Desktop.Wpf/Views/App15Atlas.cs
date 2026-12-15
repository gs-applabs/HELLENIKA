using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Automation;
using System.Globalization;

namespace Hellenika.Desktop.Wpf.Views;

// Offline geographic coordinate plot, not a political boundary map.
// All pins are from explicit editorial records; unknown coordinates are never invented.
internal sealed class App15Atlas<T> : Border where T:class
{
    internal sealed record Point(T Item,string Caption,double Latitude,double Longitude);
    private readonly Canvas canvas=new(){ClipToBounds=true,MinHeight=200};
    private readonly List<Point> points=[];
    private T? selected;
    internal event Action<T>? Selected;
    internal App15Atlas()
    {
        SetResourceReference(BackgroundProperty,"PanelAltBrush");SetResourceReference(BorderBrushProperty,"StrokeBrush");
        BorderThickness=new Thickness(1);CornerRadius=new CornerRadius(8);Padding=new Thickness(4);
        Child=canvas;AutomationProperties.SetName(this,"Σχηματική γεωγραφική προβολή · συντεταγμένες, όχι σύνορα");
        canvas.SizeChanged+=(_,_)=>Draw();
    }
    internal void Update(IEnumerable<Point> values)
    {
        points.Clear();points.AddRange(values.Where(p=>double.IsFinite(p.Latitude)&&double.IsFinite(p.Longitude)&&Math.Abs(p.Latitude)<=90&&Math.Abs(p.Longitude)<=180));
        if(selected!=null&&!points.Any(p=>Equals(p.Item,selected)))selected=null;
        Draw();
    }
    internal void Select(T? item){selected=item;Draw();}
    private void Draw()
    {
        canvas.Children.Clear();
        double width=canvas.ActualWidth,height=canvas.ActualHeight;
        if(width<100||height<100)return;
        if(points.Count==0)
        {
            var empty=new TextBlock{Text="Δεν υπάρχουν καταγεγραμμένες συντεταγμένες.",TextWrapping=TextWrapping.Wrap,Width=Math.Max(0,width-24)};
            empty.SetResourceReference(TextBlock.ForegroundProperty,"ForegroundBrush");Canvas.SetLeft(empty,12);Canvas.SetTop(empty,20);canvas.Children.Add(empty);return;
        }
        double minLat=Math.Max(-90,points.Min(p=>p.Latitude)-1),maxLat=Math.Min(90,points.Max(p=>p.Latitude)+1);
        double minLon=Math.Max(-180,points.Min(p=>p.Longitude)-1),maxLon=Math.Min(180,points.Max(p=>p.Longitude)+1);
        double latSpan=Math.Max(2,maxLat-minLat),lonSpan=Math.Max(2,maxLon-minLon);
        const double left=44,top=18,right=12,bottom=28;
        double X(double lon)=>left+(width-left-right)*(lon-minLon)/lonSpan;
        double Y(double lat)=>top+(height-top-bottom)*(maxLat-lat)/latSpan;
        for(int i=0;i<=4;i++)
        {
            double lat=minLat+latSpan*i/4,lon=minLon+lonSpan*i/4;
            AddLine(left,Y(lat),width-right,Y(lat));
            AddLine(X(lon),top,X(lon),height-bottom);
            Label(lat.ToString("F1",CultureInfo.InvariantCulture)+"°",2,Y(lat)-8);
            Label(lon.ToString("F1",CultureInfo.InvariantCulture)+"°",Math.Min(width-38,X(lon)-16),height-bottom+4);
        }
        // Group coincident locations rather than stacking inaccessible buttons.
        foreach(var group in points.GroupBy(p=>(p.Latitude,p.Longitude)))
        {
            var items=group.ToArray();var active=items.Any(p=>Equals(p.Item,selected));
            var pin=new Button{Content=items.Length>1?items.Length.ToString():"●",MinWidth=30,MinHeight=30,Padding=new Thickness(4,0,4,0),Margin=new Thickness(0),
                ToolTip=string.Join("\n",items.Select(p=>p.Caption))};
            pin.SetResourceReference(Control.ForegroundProperty,active?"AccentBrush":"ForegroundBrush");
            pin.SetResourceReference(Control.BorderBrushProperty,"AccentBrush");
            AutomationProperties.SetName(pin,string.Join(" · ",items.Select(p=>p.Caption)));
            pin.Click+=(_,_)=>{
                if(items.Length==1){Selected?.Invoke(items[0].Item);return;}
                var menu=new ContextMenu{PlacementTarget=pin};
                foreach(var item in items){var m=new MenuItem{Header=item.Caption};m.Click+=(_,_)=>Selected?.Invoke(item.Item);menu.Items.Add(m);}
                menu.IsOpen=true;
            };
            Canvas.SetLeft(pin,Math.Clamp(X(group.Key.Longitude)-15,0,width-30));Canvas.SetTop(pin,Math.Clamp(Y(group.Key.Latitude)-15,0,height-30));canvas.Children.Add(pin);
        }
        void AddLine(double x1,double y1,double x2,double y2)
        {
            var line=new Line{X1=x1,Y1=y1,X2=x2,Y2=y2,StrokeThickness=1,IsHitTestVisible=false,Opacity=.65};
            line.SetResourceReference(Shape.StrokeProperty,"StrokeBrush");canvas.Children.Add(line);
        }
        void Label(string value,double x,double y)
        {
            var label=new TextBlock{Text=value,FontSize=10,IsHitTestVisible=false};
            label.SetResourceReference(TextBlock.ForegroundProperty,"ForegroundBrush");Canvas.SetLeft(label,x);Canvas.SetTop(label,y);canvas.Children.Add(label);
        }
    }
}
