using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;

partial class Island {
 ControlTemplate optionTemplate,sliderTemplate;
 static ControlTemplate TemplateFor(string type,string body){
  return (ControlTemplate)XamlReader.Parse("<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='"+type+"'>"+body+"</ControlTemplate>");
 }
 void StyleMenu(ContextMenu m){
  m.BorderBrush=B(dark?"#525660":"#DADDE3");
  m.MaxHeight=SystemParameters.WorkArea.Height-26;
  m.Template=TemplateFor("ContextMenu",@"
    <Border BorderThickness='1' BorderBrush='{TemplateBinding BorderBrush}' Background='{TemplateBinding Background}' Padding='6' CornerRadius='10'>
     <ScrollViewer VerticalScrollBarVisibility='Auto' HorizontalScrollBarVisibility='Disabled' CanContentScroll='False'>
      <ItemsPresenter/>
     </ScrollViewer>
    </Border>");
  sliderTemplate=TemplateFor("MenuItem","<Border Padding='10,3'><ContentPresenter ContentSource='Header'/></Border>");
  optionTemplate=TemplateFor("MenuItem",@"
    <Border x:Name='bg' Padding='10,6' CornerRadius='6' Background='Transparent'>
     <Grid><Grid.ColumnDefinitions><ColumnDefinition Width='*'/><ColumnDefinition Width='24'/></Grid.ColumnDefinitions>
      <ContentPresenter ContentSource='Header' VerticalAlignment='Center'/>
      <TextBlock Grid.Column='1' Margin='4,0,0,0' x:Name='mark' Visibility='Hidden' FontFamily='Segoe Fluent Icons' Text='&#xE73E;' VerticalAlignment='Center' HorizontalAlignment='Right'/>
     </Grid>
    </Border>
    <ControlTemplate.Triggers>
     <Trigger Property='IsChecked' Value='True'><Setter TargetName='mark' Property='Visibility' Value='Visible'/></Trigger>
     <Trigger Property='IsHighlighted' Value='True'><Setter TargetName='bg' Property='Background' Value='"+(dark?"#25FFFFFF":"#14000000")+@"'/></Trigger>
    </ControlTemplate.Triggers>");
 }
}
