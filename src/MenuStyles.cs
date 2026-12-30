using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Markup;

namespace BssOverlay;

/// <summary>Udseendet af menuens knapper, kontakter og skydere: rækker som i spillets quest-tavle.</summary>
internal static class MenuStyles
{
    /// <summary>Farverne slås op, hver gang de bruges, så et nyt tema virker med det samme.</summary>
    public static void Apply(ResourceDictionary target)
    {
        Theme.Attach(target);
        target.MergedDictionaries.Add((ResourceDictionary)XamlReader.Parse(Regex.Replace(Template, "@([a-zA-Z]+)", "{DynamicResource $1}")));
    }

    private const string Template = """
<ResourceDictionary xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
  <Style x:Key="Focus"><Setter Property="Control.Template"><Setter.Value><ControlTemplate>
    <Rectangle Margin="-2" RadiusX="8" RadiusY="8" Stroke="White" StrokeThickness="2"/></ControlTemplate></Setter.Value></Setter></Style>

  <Style x:Key="Plain" TargetType="Button">
    <Setter Property="Foreground" Value="@keyink"/><Setter Property="TextElement.Foreground" Value="@keyink"/><Setter Property="FontWeight" Value="Bold"/><Setter Property="FontSize" Value="14"/><Setter Property="Padding" Value="14,6,14,4"/>
    <Setter Property="Cursor" Value="Hand"/><Setter Property="FocusVisualStyle" Value="{StaticResource Focus}"/>
    <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="Button">
      <Border x:Name="b" Background="@key" BorderBrush="@keyedge" BorderThickness="2,2,2,4" CornerRadius="7" Padding="{TemplateBinding Padding}">
        <ContentPresenter HorizontalAlignment="Center" VerticalAlignment="Center"/></Border>
      <ControlTemplate.Triggers>
        <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="b" Property="Background" Value="@keyhover"/></Trigger>
        <Trigger Property="IsPressed" Value="True"><Setter TargetName="b" Property="BorderThickness" Value="2,4,2,2"/></Trigger>
        <Trigger Property="IsEnabled" Value="False"><Setter TargetName="b" Property="Opacity" Value="0.5"/></Trigger>
      </ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter>
  </Style>

  <Style x:Key="Big" TargetType="Button">
    <Setter Property="Cursor" Value="Hand"/><Setter Property="FocusVisualStyle" Value="{StaticResource Focus}"/>
    <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="Button">
      <Border x:Name="b" Background="{TemplateBinding Background}" BorderBrush="@line" BorderThickness="2,2,2,4" CornerRadius="10" Padding="13,11,10,8"><ContentPresenter/></Border>
      <ControlTemplate.Triggers>
        <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="b" Property="BorderBrush" Value="White"/></Trigger>
        <Trigger Property="IsPressed" Value="True"><Setter TargetName="b" Property="BorderThickness" Value="2,4,2,2"/></Trigger>
      </ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter>
  </Style>

  <Style x:Key="Caption" TargetType="Button">
    <Setter Property="Foreground" Value="@text"/><Setter Property="Width" Value="30"/><Setter Property="Height" Value="28"/><Setter Property="Margin" Value="5,0,0,0"/>
    <Setter Property="FocusVisualStyle" Value="{StaticResource Focus}"/>
    <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="Button">
      <Border x:Name="b" Background="@board" BorderBrush="@line" BorderThickness="1.5" CornerRadius="7"><ContentPresenter HorizontalAlignment="Center" VerticalAlignment="Center"/></Border>
      <ControlTemplate.Triggers><Trigger Property="IsMouseOver" Value="True"><Setter TargetName="b" Property="BorderBrush" Value="White"/></Trigger></ControlTemplate.Triggers>
    </ControlTemplate></Setter.Value></Setter>
  </Style>

  <Style x:Key="Nav" TargetType="RadioButton">
    <Setter Property="Foreground" Value="@text"/><Setter Property="Cursor" Value="Hand"/><Setter Property="FocusVisualStyle" Value="{StaticResource Focus}"/>
    <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="RadioButton">
      <Border x:Name="b" Background="Transparent" BorderBrush="Transparent" BorderThickness="2" CornerRadius="9" Padding="9,5,8,2"><ContentPresenter/></Border>
      <ControlTemplate.Triggers>
        <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="b" Property="BorderBrush" Value="@hover"/></Trigger>
        <Trigger Property="IsChecked" Value="True"><Setter TargetName="b" Property="Background" Value="@head"/></Trigger>
      </ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter>
  </Style>

  <Style x:Key="Pick" TargetType="ToggleButton">
    <Setter Property="Cursor" Value="Hand"/><Setter Property="FocusVisualStyle" Value="{StaticResource Focus}"/>
    <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="ToggleButton">
      <Border x:Name="b" Background="@card" BorderBrush="Transparent" BorderThickness="2" CornerRadius="7" Padding="5,4,4,4"><Grid>
        <ContentPresenter x:Name="c" Opacity="0.5"/>
        <Border x:Name="m" Width="15" Height="15" CornerRadius="8" Background="#3DDC72" HorizontalAlignment="Right" VerticalAlignment="Top" Margin="0,-2,-1,0" Visibility="Hidden">
          <Path Data="M3.5,7.5 L6.3,10.2 L11.3,4.7" Stroke="#08210F" StrokeThickness="2.2" StrokeStartLineCap="Round" StrokeEndLineCap="Round"/></Border></Grid></Border>
      <ControlTemplate.Triggers>
        <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="b" Property="Background" Value="@hover"/><Setter TargetName="c" Property="Opacity" Value="0.85"/></Trigger>
        <Trigger Property="IsChecked" Value="True"><Setter TargetName="b" Property="Background" Value="@on"/><Setter TargetName="b" Property="BorderBrush" Value="#3DDC72"/><Setter TargetName="m" Property="Visibility" Value="Visible"/><Setter TargetName="c" Property="Opacity" Value="1"/></Trigger>
      </ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter>
  </Style>

  <Style x:Key="Choice" TargetType="RadioButton">
    <Setter Property="Cursor" Value="Hand"/><Setter Property="FocusVisualStyle" Value="{StaticResource Focus}"/>
    <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="RadioButton">
      <Border x:Name="b" Background="@card" BorderBrush="Transparent" BorderThickness="2" CornerRadius="7" Padding="8,6,6,4"><ContentPresenter/></Border>
      <ControlTemplate.Triggers>
        <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="b" Property="Background" Value="@hover"/></Trigger>
        <Trigger Property="IsChecked" Value="True"><Setter TargetName="b" Property="Background" Value="@on"/><Setter TargetName="b" Property="BorderBrush" Value="#3DDC72"/></Trigger>
      </ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter>
  </Style>

  <Style x:Key="Switch" TargetType="CheckBox">
    <Setter Property="Foreground" Value="@ink"/><Setter Property="Cursor" Value="Hand"/><Setter Property="FocusVisualStyle" Value="{StaticResource Focus}"/>
    <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="CheckBox">
      <Border x:Name="b" Background="@card" CornerRadius="7" Height="34" Padding="12,0,7,0"><DockPanel>
        <Border x:Name="p" DockPanel.Dock="Right" Width="58" Height="22" CornerRadius="11" Background="#4A5058" VerticalAlignment="Center"><Grid>
          <Ellipse x:Name="k" Width="16" Height="16" Fill="#C4CAD0" HorizontalAlignment="Left" Margin="3,0,3,0"/>
          <TextBlock x:Name="w" Text="OFF" FontSize="12.5" FontWeight="Black" Foreground="#E3E7EA" HorizontalAlignment="Right" VerticalAlignment="Center" Margin="9,2,8,0"/></Grid></Border>
        <ContentPresenter x:Name="c" VerticalAlignment="Center" Margin="0,3,0,0" Opacity="0.7"/></DockPanel></Border>
      <ControlTemplate.Triggers>
        <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="b" Property="Background" Value="@hover"/></Trigger>
        <Trigger Property="IsChecked" Value="True"><Setter TargetName="p" Property="Background" Value="#3DDC72"/><Setter TargetName="k" Property="HorizontalAlignment" Value="Right"/><Setter TargetName="k" Property="Fill" Value="White"/><Setter TargetName="w" Property="Text" Value="ON"/><Setter TargetName="w" Property="Foreground" Value="#08210F"/><Setter TargetName="w" Property="HorizontalAlignment" Value="Left"/><Setter TargetName="c" Property="Opacity" Value="1"/></Trigger>
      </ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter>
  </Style>

  <Style x:Key="Power" TargetType="CheckBox">
    <Setter Property="Cursor" Value="Hand"/><Setter Property="FocusVisualStyle" Value="{StaticResource Focus}"/><Setter Property="VerticalAlignment" Value="Center"/>
    <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="CheckBox">
      <Border x:Name="p" Width="84" Height="30" CornerRadius="15" Background="#4A5058" BorderBrush="#101114" BorderThickness="2"><Grid>
        <Ellipse x:Name="k" Width="20" Height="20" Fill="#C4CAD0" HorizontalAlignment="Left" Margin="3,0,3,0"/>
        <TextBlock x:Name="w" Text="OFF" FontSize="16" FontWeight="Black" Foreground="#E3E7EA" HorizontalAlignment="Right" VerticalAlignment="Center" Margin="13,3,13,0"/></Grid></Border>
      <ControlTemplate.Triggers>
        <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="p" Property="BorderBrush" Value="White"/></Trigger>
        <Trigger Property="IsChecked" Value="True"><Setter TargetName="p" Property="Background" Value="#3DDC72"/><Setter TargetName="k" Property="HorizontalAlignment" Value="Right"/><Setter TargetName="k" Property="Fill" Value="White"/><Setter TargetName="w" Property="Text" Value="ON"/><Setter TargetName="w" Property="Foreground" Value="#08210F"/><Setter TargetName="w" Property="HorizontalAlignment" Value="Left"/></Trigger>
      </ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter>
  </Style>

  <Style x:Key="Card" TargetType="ToggleButton">
    <Setter Property="Cursor" Value="Hand"/><Setter Property="FocusVisualStyle" Value="{StaticResource Focus}"/>
    <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="ToggleButton">
      <Border x:Name="b" Background="@card" BorderBrush="@line" BorderThickness="2" CornerRadius="12" Padding="10,8,8,6"><ContentPresenter x:Name="c" Opacity="0.65"/></Border>
      <ControlTemplate.Triggers>
        <Trigger Property="IsChecked" Value="True"><Setter TargetName="b" Property="Background" Value="@on"/><Setter TargetName="b" Property="BorderBrush" Value="#3DDC72"/><Setter TargetName="c" Property="Opacity" Value="1"/></Trigger>
        <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="b" Property="BorderBrush" Value="White"/><Setter TargetName="c" Property="Opacity" Value="1"/></Trigger>
      </ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter>
  </Style>

  <Style x:Key="Slide" TargetType="Slider">
    <Setter Property="Cursor" Value="SizeWE"/><Setter Property="FocusVisualStyle" Value="{StaticResource Focus}"/>
    <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="Slider">
      <Border Background="@card" CornerRadius="6" Height="32"><Border x:Name="PART_Fill" Background="@fill" CornerRadius="6" HorizontalAlignment="Left"/></Border>
    </ControlTemplate></Setter.Value></Setter>
  </Style>

  <Style x:Key="Field" TargetType="TextBox">
    <Setter Property="Foreground" Value="#16222B"/><Setter Property="Background" Value="White"/><Setter Property="BorderBrush" Value="@line"/><Setter Property="BorderThickness" Value="2"/>
    <Setter Property="Padding" Value="6,5,6,2"/><Setter Property="FontWeight" Value="Bold"/>
  </Style>

  <Style TargetType="ScrollBar">
    <Setter Property="Width" Value="10"/>
    <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="ScrollBar">
      <Track x:Name="PART_Track" IsDirectionReversed="True"><Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType="Thumb"><Border CornerRadius="5" Background="@text" Opacity="0.5"/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb></Track>
    </ControlTemplate></Setter.Value></Setter>
  </Style>
</ResourceDictionary>
""";
}
