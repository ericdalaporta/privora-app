using System.Windows;
using System.Windows.Markup;
using System.Windows.Media;

namespace Privora.App
{
    /// <summary>
    /// Visual tokens. Plum ink on a pale lilac-grey page, one violet accent; amber only for deadlines and red only for
    /// overdue or destructive actions. In Windows high-contrast mode every colour falls back to system colours.
    /// </summary>
    public static class Theme
    {
        public static bool HighContrast { get { return SystemParameters.HighContrast; } }

        private static Brush B(string hex, Brush hc)
        {
            if (HighContrast) return hc;
            var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            b.Freeze();
            return b;
        }

        public static Brush Page { get { return B("#F2F0F7", SystemColors.WindowBrush); } }
        public static Brush Surface { get { return B("#FFFFFF", SystemColors.WindowBrush); } }
        public static Brush Border { get { return B("#DAD5E6", SystemColors.WindowTextBrush); } }
        public static Brush Text { get { return B("#221B33", SystemColors.WindowTextBrush); } }
        public static Brush Muted { get { return B("#5D566E", SystemColors.WindowTextBrush); } }
        public static Brush Accent { get { return B("#5B3FD0", SystemColors.HighlightBrush); } }
        public static Brush AccentSoft { get { return B("#ECE7FC", SystemColors.WindowBrush); } }
        public static Brush Danger { get { return B("#B3261E", SystemColors.WindowTextBrush); } }
        public static Brush DangerSoft { get { return B("#FCEBEA", SystemColors.WindowBrush); } }
        public static Brush Warn { get { return B("#7A4B00", SystemColors.WindowTextBrush); } }
        public static Brush WarnSoft { get { return B("#FFF3DC", SystemColors.WindowBrush); } }
        public static Brush Info { get { return B("#2B4C8C", SystemColors.WindowTextBrush); } }
        public static Brush InfoSoft { get { return B("#EAF0FB", SystemColors.WindowBrush); } }
        public static Brush Success { get { return B("#1E6B47", SystemColors.WindowTextBrush); } }
        public static Brush SuccessSoft { get { return B("#E5F4EC", SystemColors.WindowBrush); } }

        public static readonly FontFamily Font = new FontFamily("Segoe UI Variable Text, Segoe UI");
        public static readonly FontFamily Display = new FontFamily("Segoe UI Variable Display, Segoe UI");
        public static readonly FontFamily Mono = new FontFamily("Cascadia Mono, Consolas");

        /// <summary>Control styles (focus visuals, buttons, inputs, tabs). Skipped in high-contrast mode to keep system rendering.</summary>
        public static ResourceDictionary Styles()
        {
            if (HighContrast) return new ResourceDictionary();
            const string xaml = @"
<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
                    xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
  <Style x:Key='FocusRing'>
    <Setter Property='Control.Template'>
      <Setter.Value>
        <ControlTemplate>
          <Rectangle Margin='-3' StrokeThickness='2' Stroke='#221B33' RadiusX='8' RadiusY='8' SnapsToDevicePixels='True'/>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>
  <Style x:Key='BtnBase' TargetType='Button'>
    <Setter Property='FocusVisualStyle' Value='{StaticResource FocusRing}'/>
    <Setter Property='Padding' Value='16,8'/>
    <Setter Property='Margin' Value='0,0,8,0'/>
    <Setter Property='MinHeight' Value='36'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='FontSize' Value='14'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='Button'>
          <Border x:Name='bd' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}'
                  BorderThickness='{TemplateBinding BorderThickness}' CornerRadius='8' Padding='{TemplateBinding Padding}'>
            <ContentPresenter HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}' VerticalAlignment='Center' RecognizesAccessKey='True'/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='bd' Property='Opacity' Value='0.9'/></Trigger>
            <Trigger Property='IsPressed' Value='True'><Setter TargetName='bd' Property='Opacity' Value='0.78'/></Trigger>
            <Trigger Property='IsEnabled' Value='False'><Setter TargetName='bd' Property='Opacity' Value='0.45'/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>
  <Style x:Key='Primary' TargetType='Button' BasedOn='{StaticResource BtnBase}'>
    <Setter Property='Background' Value='#5B3FD0'/><Setter Property='Foreground' Value='White'/>
    <Setter Property='BorderBrush' Value='#5B3FD0'/><Setter Property='BorderThickness' Value='1'/>
    <Setter Property='FontWeight' Value='SemiBold'/>
  </Style>
  <Style x:Key='Secondary' TargetType='Button' BasedOn='{StaticResource BtnBase}'>
    <Setter Property='Background' Value='White'/><Setter Property='Foreground' Value='#221B33'/>
    <Setter Property='BorderBrush' Value='#B8B0CC'/><Setter Property='BorderThickness' Value='1'/>
  </Style>
  <Style x:Key='Quiet' TargetType='Button' BasedOn='{StaticResource BtnBase}'>
    <Setter Property='Background' Value='Transparent'/><Setter Property='Foreground' Value='#5B3FD0'/>
    <Setter Property='BorderThickness' Value='0'/><Setter Property='Padding' Value='6,6'/>
  </Style>
  <Style x:Key='Danger' TargetType='Button' BasedOn='{StaticResource BtnBase}'>
    <Setter Property='Background' Value='White'/><Setter Property='Foreground' Value='#B3261E'/>
    <Setter Property='BorderBrush' Value='#E2A7A2'/><Setter Property='BorderThickness' Value='1'/>
  </Style>
  <Style x:Key='Tile' TargetType='Button'>
    <Setter Property='FocusVisualStyle' Value='{StaticResource FocusRing}'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='HorizontalContentAlignment' Value='Stretch'/>
    <Setter Property='VerticalContentAlignment' Value='Stretch'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='Button'>
          <Border x:Name='bd' Background='White' BorderBrush='#DAD5E6' BorderThickness='1' CornerRadius='14' Padding='22,20'>
            <ContentPresenter RecognizesAccessKey='True'/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='bd' Property='BorderBrush' Value='#5B3FD0'/></Trigger>
            <Trigger Property='IsPressed' Value='True'><Setter TargetName='bd' Property='Background' Value='#ECE7FC'/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>
  <Style TargetType='TextBox'>
    <Setter Property='Padding' Value='8,6'/><Setter Property='FontSize' Value='14'/>
    <Setter Property='BorderBrush' Value='#B8B0CC'/><Setter Property='MinHeight' Value='34'/>
  </Style>
  <Style TargetType='ComboBox'><Setter Property='FontSize' Value='14'/><Setter Property='MinHeight' Value='34'/><Setter Property='Padding' Value='8,6'/></Style>
  <Style TargetType='DatePicker'><Setter Property='FontSize' Value='14'/><Setter Property='MinHeight' Value='34'/></Style>
  <Style TargetType='CheckBox'><Setter Property='FontSize' Value='14'/><Setter Property='Margin' Value='0,6'/><Setter Property='FocusVisualStyle' Value='{StaticResource FocusRing}'/></Style>
  <Style TargetType='RadioButton'><Setter Property='FontSize' Value='14'/><Setter Property='Margin' Value='0,4'/></Style>
  <Style TargetType='TabItem'>
    <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='TabItem'>
          <Grid Margin='0,0,6,0'>
            <Border x:Name='bd' Padding='16,9,16,10' CornerRadius='8,8,0,0' Background='Transparent' BorderThickness='2' BorderBrush='Transparent'>
              <ContentPresenter x:Name='cp' ContentSource='Header' RecognizesAccessKey='True' TextElement.FontSize='14.5' TextElement.Foreground='#5D566E'/>
            </Border>
            <Rectangle x:Name='bar' Height='3' VerticalAlignment='Bottom' Fill='Transparent' Margin='8,0'/>
          </Grid>
          <ControlTemplate.Triggers>
            <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='bd' Property='Background' Value='#ECE7FC'/></Trigger>
            <Trigger Property='IsSelected' Value='True'>
              <Setter TargetName='bar' Property='Fill' Value='#5B3FD0'/>
              <Setter TargetName='cp' Property='TextElement.Foreground' Value='#221B33'/>
              <Setter TargetName='cp' Property='TextElement.FontWeight' Value='SemiBold'/>
            </Trigger>
            <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='bd' Property='BorderBrush' Value='#221B33'/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>
  <Style TargetType='TabControl'>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='TabControl'>
          <DockPanel>
            <Border DockPanel.Dock='Top' BorderBrush='#DAD5E6' BorderThickness='0,0,0,1'>
              <TabPanel IsItemsHost='True' KeyboardNavigation.TabIndex='1'/>
            </Border>
            <ContentPresenter x:Name='PART_SelectedContentHost' ContentSource='SelectedContent' KeyboardNavigation.TabNavigation='Local' KeyboardNavigation.TabIndex='2'/>
          </DockPanel>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>
  <Style TargetType='ListBoxItem'>
    <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
    <Setter Property='Padding' Value='10,8'/>
    <Setter Property='HorizontalContentAlignment' Value='Stretch'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='ListBoxItem'>
          <Border x:Name='bd' Padding='{TemplateBinding Padding}' CornerRadius='10' Background='Transparent' BorderThickness='2' BorderBrush='Transparent' Margin='0,1'>
            <ContentPresenter HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}'/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='bd' Property='Background' Value='#F7F5FC'/></Trigger>
            <Trigger Property='IsSelected' Value='True'><Setter TargetName='bd' Property='Background' Value='#ECE7FC'/></Trigger>
            <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='bd' Property='BorderBrush' Value='#221B33'/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>
  <Style x:Key='NavTab' TargetType='ListBoxItem'>
    <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
    <Setter Property='Foreground' Value='#5D566E'/>
    <Setter Property='FontSize' Value='15'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='ListBoxItem'>
          <Grid Margin='4,0'>
            <Border x:Name='bd' Padding='14,14,14,12' CornerRadius='8' Background='Transparent' BorderThickness='2' BorderBrush='Transparent' Margin='0,6,0,6'>
              <ContentPresenter/>
            </Border>
            <Rectangle x:Name='bar' Height='3' VerticalAlignment='Bottom' Fill='Transparent' RadiusX='1.5' RadiusY='1.5' Margin='10,0'/>
          </Grid>
          <ControlTemplate.Triggers>
            <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='bd' Property='Background' Value='#F2F0F7'/></Trigger>
            <Trigger Property='IsSelected' Value='True'>
              <Setter TargetName='bar' Property='Fill' Value='#5B3FD0'/>
              <Setter Property='Foreground' Value='#221B33'/>
              <Setter Property='FontWeight' Value='SemiBold'/>
            </Trigger>
            <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='bd' Property='BorderBrush' Value='#221B33'/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>
</ResourceDictionary>";
            return (ResourceDictionary)XamlReader.Parse(xaml);
        }
    }
}
