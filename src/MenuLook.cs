using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;

// Menus and scroll bars in the style of the dock.
partial class Luna{
 const string Xaml="xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'";
 static ResourceDictionary MenuLook(){
  bool light=opt.Theme==1;string back=Back("#F7F8FD","#302653","#272834"),ink=light?"#20263B":"#F5F5FC",hover=light?"#16000000":"#24FFFFFF",line=light?"#22000000":"#2EFFFFFF";
  string time=Time(190).ToString(@"hh\:mm\:ss\.fff"),ease="<DoubleAnimation.EasingFunction><CubicEase EasingMode='EaseOut'/></DoubleAnimation.EasingFunction></DoubleAnimation>";
  string enter=!Moves?"":"<ControlTemplate.Triggers><EventTrigger RoutedEvent='FrameworkElement.Loaded'><BeginStoryboard><Storyboard><DoubleAnimation Storyboard.TargetName='Sheet' Storyboard.TargetProperty='Opacity' From='0' Duration='"+time+"'>"+ease+"<DoubleAnimation Storyboard.TargetName='Sheet' Storyboard.TargetProperty='RenderTransform.ScaleX' From='.92' Duration='"+time+"'>"+ease+"<DoubleAnimation Storyboard.TargetName='Sheet' Storyboard.TargetProperty='RenderTransform.ScaleY' From='.92' Duration='"+time+"'>"+ease+"</Storyboard></BeginStoryboard></EventTrigger></ControlTemplate.Triggers>";
  return (ResourceDictionary)XamlReader.Parse(@"<ResourceDictionary "+Xaml+@">
 <Style TargetType='ContextMenu'><Setter Property='FontFamily' Value='Segoe UI'/><Setter Property='HasDropShadow' Value='False'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ContextMenu'>
  <Border x:Name='Sheet' Margin='8' Padding='6' CornerRadius='13' RenderTransformOrigin='.5,1' Background='"+back+@"' BorderBrush='"+line+@"' BorderThickness='1'><Border.Effect><DropShadowEffect BlurRadius='9' ShadowDepth='2' Opacity='.35' Direction='270'/></Border.Effect><Border.RenderTransform><ScaleTransform/></Border.RenderTransform>
   <ScrollViewer VerticalScrollBarVisibility='Auto'><StackPanel IsItemsHost='True' KeyboardNavigation.DirectionalNavigation='Cycle'/></ScrollViewer></Border>"+enter+@"</ControlTemplate></Setter.Value></Setter></Style>
 <Style TargetType='MenuItem'><Setter Property='Foreground' Value='"+ink+@"'/><Setter Property='FontSize' Value='13'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='MenuItem'>
  <Border x:Name='B' CornerRadius='8' Background='Transparent' Padding='8,7,16,7'><StackPanel Orientation='Horizontal'>
   <TextBlock Text='{TemplateBinding InputGestureText}' Width='24' FontFamily='Segoe Fluent Icons, Segoe MDL2 Assets' FontSize='14' Opacity='.8' VerticalAlignment='Center'/>
   <TextBlock Text='{Binding Header,RelativeSource={RelativeSource TemplatedParent}}' MaxWidth='330' TextTrimming='CharacterEllipsis' VerticalAlignment='Center'/></StackPanel></Border>
  <ControlTemplate.Triggers><Trigger Property='IsHighlighted' Value='True'><Setter TargetName='B' Property='Background' Value='"+hover+@"'/></Trigger><Trigger Property='IsEnabled' Value='False'><Setter TargetName='B' Property='Opacity' Value='.55'/><Setter TargetName='B' Property='Padding' Value='8,5,16,3'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
 <Style x:Key='{x:Static MenuItem.SeparatorStyleKey}' TargetType='Separator'><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Separator'><Border Height='1' Margin='8,5' Background='"+line+@"'/></ControlTemplate></Setter.Value></Setter></Style>
</ResourceDictionary>");
 }
 static Style ThinBar(string color){
  return (Style)XamlReader.Parse(@"<Style "+Xaml+@" TargetType='ScrollBar'><Setter Property='Width' Value='8'/><Setter Property='MinWidth' Value='8'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ScrollBar'>
 <Grid Background='Transparent'><Track Name='PART_Track' IsDirectionReversed='True'>
  <Track.DecreaseRepeatButton><RepeatButton Command='ScrollBar.PageUpCommand' Opacity='0'/></Track.DecreaseRepeatButton>
  <Track.Thumb><Thumb MinHeight='28'><Thumb.Template><ControlTemplate TargetType='Thumb'><Border CornerRadius='2.5' Margin='2,0,1,0' Background='"+color+@"'/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
  <Track.IncreaseRepeatButton><RepeatButton Command='ScrollBar.PageDownCommand' Opacity='0'/></Track.IncreaseRepeatButton>
 </Track></Grid></ControlTemplate></Setter.Value></Setter></Style>");
 }
 void Add(string title,Action a,string glyph=""){var item=new MenuItem{Header=title,InputGestureText=glyph};item.Click+=delegate{a();};popup.Items.Add(item);}
 void AddHeading(string title){popup.Items.Add(new MenuItem{Header=title,IsEnabled=false,FontSize=11.5});}
}
