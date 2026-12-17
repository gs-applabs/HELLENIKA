using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Automation;
using System.Globalization;
using System.Text.Json;

namespace Hellenika.Desktop.Wpf.Views;

// Offline Natural Earth land basemap with explicit geographic author records; no political boundaries.
// All pins are from explicit editorial records; unknown coordinates are never invented.
internal sealed class App15Atlas<T> : Border where T:class
{
    internal sealed record Point(T Item,string Caption,double Latitude,double Longitude);
    private readonly Canvas canvas=new(){ClipToBounds=true,MinHeight=200};
    private readonly List<Point> points=[];
    private T? selected;
    private readonly List<(Button Pin,Point[] Items)> pins=[];
    private sealed record Land(double[][][] Rings,double MinLat,double MaxLat,double MinLon,double MaxLon);
    private static readonly Lazy<Land[]> land=new(LoadLand);
    private static Land[] LoadLand()
    {
        try
        {
            using var source=typeof(App15Atlas<T>).Assembly.GetManifestResourceStream("App15Atlas.NaturalEarth");
            if(source==null)return [];
            using var doc=JsonDocument.Parse(source);
            var polygons=doc.RootElement.GetProperty("polygons").Deserialize<double[][][][]>()??[];
            return polygons.Where(p=>p.Length>0&&p[0].Length>=4).Select(p=>{
                var coordinates=p.SelectMany(r=>r).ToArray();
                return new Land(p,coordinates.Min(q=>q[1]),coordinates.Max(q=>q[1]),coordinates.Min(q=>q[0]),coordinates.Max(q=>q[0]));
            }).ToArray();
        }
        catch(System.IO.IOException){return [];}
        catch(JsonException){return [];}
    }
    internal event Action<T>? Selected;
    internal App15Atlas()
    {
        SetResourceReference(BackgroundProperty,"PanelAltBrush");SetResourceReference(BorderBrushProperty,"StrokeBrush");
        BorderThickness=new Thickness(1);CornerRadius=new CornerRadius(8);Padding=new Thickness(4);
        Child=canvas;AutomationProperties.SetName(this,"Γεωγραφικός άτλαντας · Natural Earth 1:50m · ενδεικτικές συντεταγμένες, όχι σύνορα");
        canvas.SizeChanged+=(_,_)=>Draw();
    }
    internal void Update(IEnumerable<Point> values)
    {
        points.Clear();points.AddRange(values.Where(p=>double.IsFinite(p.Latitude)&&double.IsFinite(p.Longitude)&&Math.Abs(p.Latitude)<=90&&Math.Abs(p.Longitude)<=180));
        if(selected!=null&&!points.Any(p=>Equals(p.Item,selected)))selected=null;
        Draw();
    }
    internal void Select(T? item)
    {
        selected=item;
        foreach(var p in pins) StylePin(p.Pin,p.Items);
    }
    private void StylePin(Button pin, Point[] items)
    {
        bool active=items.Any(p=>Equals(p.Item,selected));
        pin.Content=(active?"✓ ":"")+(items.Length>1?items.Length.ToString():"●");
        pin.BorderThickness=new Thickness(active?3:1);
        pin.SetResourceReference(Control.ForegroundProperty,active?"AccentBrush":"ForegroundBrush");
        Panel.SetZIndex(pin,active?2:1);
        AutomationProperties.SetName(pin,(active?"Επιλεγμένη θέση · ":"")+string.Join(" · ",items.Select(p=>p.Caption)));
    }
    private void Draw()
    {
        T[]? focusedItems = canvas.IsKeyboardFocusWithin && System.Windows.Input.Keyboard.FocusedElement is Button focused ? focused.Tag as T[] : null;
        Button? restoreFocus = null;
        canvas.Children.Clear();pins.Clear();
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
        // Draw only polygons whose geographical extent intersects the visible area.
        var shape=new StreamGeometry{FillRule=FillRule.EvenOdd};
        using(var context=shape.Open())
        {
            foreach(var p in land.Value.Where(p=>p.MaxLat>=minLat&&p.MinLat<=maxLat&&p.MaxLon>=minLon&&p.MinLon<=maxLon))
                foreach(var ring in p.Rings)
                {
                    if(ring.Length<4)continue;
                    context.BeginFigure(new System.Windows.Point(X(ring[0][0]),Y(ring[0][1])),true,true);
                    context.PolyLineTo(ring.Skip(1).Select(q=>new System.Windows.Point(X(q[0]),Y(q[1]))).ToArray(),true,false);
                }
        }
        shape.Freeze();
        var outline=new System.Windows.Shapes.Path{Data=shape,IsHitTestVisible=false,StrokeThickness=.75,Opacity=.30};
        outline.SetResourceReference(Shape.FillProperty,"AccentBrush");outline.SetResourceReference(Shape.StrokeProperty,"ForegroundBrush");
        canvas.Children.Add(outline);
        for(int i=0;i<=4;i++)
        {
            double lat=minLat+latSpan*i/4,lon=minLon+lonSpan*i/4;
            AddLine(left,Y(lat),width-right,Y(lat));
            AddLine(X(lon),top,X(lon),height-bottom);
            Label(lat.ToString("F1",CultureInfo.InvariantCulture)+"°",2,Y(lat)-8);
            Label(lon.ToString("F1",CultureInfo.InvariantCulture)+"°",Math.Min(width-38,X(lon)-16),height-bottom+4);
        }
        // Group screen-space collisions as well as identical coordinates. Keep actual
        // geographic values untouched; a cluster menu lists every represented record.
        const double pinWidth=48,pinHeight=34;
        var clusters=new List<(double X,double Y,List<Point> Items)>();
        foreach(var point in points.OrderBy(p=>p.Latitude).ThenBy(p=>p.Longitude).ThenBy(p=>p.Caption,StringComparer.Ordinal))
        {
            double px=Math.Clamp(X(point.Longitude)-pinWidth/2,0,width-pinWidth);
            double py=Math.Clamp(Y(point.Latitude)-pinHeight/2,0,height-pinHeight);
            int collision=clusters.FindIndex(c=>Math.Abs(c.X-px)<pinWidth+2&&Math.Abs(c.Y-py)<pinHeight+2);
            if(collision>=0)clusters[collision].Items.Add(point);
            else clusters.Add((px,py,new List<Point>{point}));
        }
        foreach(var group in clusters)
        {
            var items=group.Items.ToArray();
            var pin=new Button{Tag=items.Select(p=>p.Item).ToArray(),Width=pinWidth,Height=pinHeight,Padding=new Thickness(2,0,2,0),Margin=new Thickness(0),
                ToolTip=string.Join("\n",items.Select(p=>p.Caption))};
            pin.SetResourceReference(Control.BorderBrushProperty,"AccentBrush");
            StylePin(pin,items);
            if(focusedItems!=null&&items.Any(p=>focusedItems.Contains(p.Item))&&(restoreFocus==null||items.Any(p=>Equals(p.Item,selected))))restoreFocus=pin;
            pin.Click+=(_,_)=>{
                if(items.Length==1){Selected?.Invoke(items[0].Item);return;}
                var menu=new ContextMenu{PlacementTarget=pin};
                foreach(var item in items){var m=new MenuItem{Header=item.Caption};m.Click+=(_,_)=>Selected?.Invoke(item.Item);menu.Items.Add(m);}
                menu.IsOpen=true;
            };
            Canvas.SetLeft(pin,group.X);Canvas.SetTop(pin,group.Y);canvas.Children.Add(pin);pins.Add((pin,items));
        }
        restoreFocus?.Focus();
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
