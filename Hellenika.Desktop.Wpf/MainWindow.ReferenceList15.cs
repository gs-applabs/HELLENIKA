using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Automation;

namespace Hellenika.Desktop.Wpf;

public partial class MainWindow
{
    // One shared native list presentation for existing reference dialogs.
    private static void ConfigureReferenceList15(ListBox list,string property)
    {
        list.DisplayMemberPath="";
        list.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        ScrollViewer.SetHorizontalScrollBarVisibility(list,ScrollBarVisibility.Disabled);
        ScrollViewer.SetVerticalScrollBarVisibility(list,ScrollBarVisibility.Auto);
        ScrollViewer.SetCanContentScroll(list,true);
        VirtualizingPanel.SetIsVirtualizing(list,true);
        VirtualizingPanel.SetVirtualizationMode(list,VirtualizationMode.Recycling);
        var text=new FrameworkElementFactory(typeof(TextBlock));
        text.SetBinding(TextBlock.TextProperty,new Binding(property));
        text.SetValue(TextBlock.TextWrappingProperty,TextWrapping.Wrap);
        text.SetValue(TextBlock.MarginProperty,new Thickness(8,5,8,5));
        list.ItemTemplate=new DataTemplate{VisualTree=text};
    }

    private static FrameworkElement LabelledFilter15(string caption,Control control)
    {
        var stack=new StackPanel{Margin=new Thickness(0,0,8,6)};
        var label=new Label{Content=caption,Target=control,Padding=new Thickness(0,0,0,2)};
        stack.Children.Add(label);stack.Children.Add(control);
        AutomationProperties.SetLabeledBy(control,label);
        return stack;
    }
}
