using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Markup;

namespace KeroseneSetup
{
    // The design tokens in docs/DESIGN.md. With a Windows contrast theme on, every brush is a system colour.
    static class K
    {
        public static Brush Base, Surface, Raised, Hover, Line, Text, Muted, Faint, Accent, Good, Warn, Brand, OnBrand,
            Tint, Scrim, Close, Disabled;
        public static FontFamily Display, Sans, Wide, Mono, Icons;
        public static bool Contrast;
        public static bool ForceContrast { get; set; }

        static SolidColorBrush Hex(string color)
        {
            var b = (SolidColorBrush) new BrushConverter().ConvertFromString(color);
            b.Freeze();
            return b;
        }

        public static void Load()
        {
            Contrast = SystemParameters.HighContrast || ForceContrast;
            if (Contrast)
            {
                Base = Surface = Raised = SystemColors.WindowBrush;
                Hover = Tint = SystemColors.HighlightBrush;
                Line = Text = Muted = Faint = Good = Warn = SystemColors.WindowTextBrush;
                Accent = Brand = SystemColors.HighlightBrush;
                OnBrand = SystemColors.HighlightTextBrush;
                Scrim = SystemColors.WindowBrush;
                Close = SystemColors.HighlightBrush;
                Disabled = SystemColors.GrayTextBrush;
            }
            else
            {
                Base = Hex("#0D0918");
                Surface = Hex("#150F22");
                Raised = Hex("#1E1630");
                Hover = Hex("#2A2040");
                Line = Hex("#1FFFFFFF");
                Text = Hex("#F3EFF8");
                Muted = Hex("#ADA4BE");
                Faint = Hex("#8C839E");
                Accent = Hex("#FF1F5A");
                Good = Hex("#6FE3BF");
                Warn = Hex("#FFB547");
                OnBrand = Hex("#160F20");
                Tint = Hex("#241228");
                Scrim = Hex("#C70A0713");
                Close = Hex("#C42B1C");
                Disabled = Faint;
                var g = new LinearGradientBrush { StartPoint = new Point(0, 0.3), EndPoint = new Point(1, 0.7) };
                g.GradientStops.Add(new GradientStop(Color.FromRgb(0xFF, 0x5A, 0x1F), 0));
                g.GradientStops.Add(new GradientStop(Color.FromRgb(0xFF, 0x1F, 0x5A), 0.5));
                g.GradientStops.Add(new GradientStop(Color.FromRgb(0xE0, 0x00, 0x7F), 1));
                g.Freeze();
                Brand = g;
            }
            string fonts = Fonts();
            Display = Family(fonts, "Kerosene Display", "Bahnschrift SemiCondensed, Segoe UI");
            Sans = Family(fonts, "Kerosene Sans", "Segoe UI");
            Wide = Family(fonts, "Kerosene Sans Wide", "Segoe UI");
            Mono = Family(fonts, "Kerosene Mono", "Cascadia Mono, Consolas");
            Icons = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");
        }

        // WPF loads fonts from files, so the embedded ones are written once to a folder named after their contents.
        static string Fonts()
        {
            try
            {
                var names = new[] { "display-800", "sans-400", "sans-600", "sans-wide-700", "mono-400" };
                var data = names.Select(n => Release.Resource("font-" + n + ".ttf")).ToArray();
                string id = Files.Hash(data.SelectMany(d => Files.Utf8.GetBytes(Files.Hash(d))).ToArray()).Substring(0, 12);
                string dir = Path.Combine(Path.GetTempPath(), "KeroseneSetup-fonts-" + id);
                Directory.CreateDirectory(dir);
                for (int i = 0; i < names.Length; i++)
                {
                    string file = Path.Combine(dir, names[i] + ".ttf");
                    if (Files.Digest(file) != Files.Hash(data[i]))
                        File.WriteAllBytes(file, data[i]);
                }
                return dir;
            }
            catch (Exception)
            {
                return null;
            }
        }

        static FontFamily Family(string dir, string name, string fallback)
        {
            if (dir == null)
                return new FontFamily(fallback);
            return new FontFamily(new Uri(dir + Path.DirectorySeparatorChar), "./#" + name + ", " + fallback);
        }

        public static void Apply(FrameworkElement root)
        {
            var r = root.Resources;
            foreach (var f in typeof(K).GetFields().Where(f => f.FieldType == typeof(Brush)))
                r["K." + f.Name] = f.GetValue(null);
            r["K.WideFont"] = Wide;
            r["K.SansFont"] = Sans;
            r["K.IconFont"] = Icons;
            r.MergedDictionaries.Add((ResourceDictionary)XamlReader.Parse(Templates));
        }

        // Square controls as on kerosene.gg. States go in style triggers so a style can be based on another.
        const string Templates = @"
<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
                    xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
  <Style x:Key='K.Focus'>
    <Setter Property='Control.Template'><Setter.Value><ControlTemplate>
      <Rectangle Margin='-3' Stroke='{DynamicResource K.Accent}' StrokeThickness='2' SnapsToDevicePixels='True'/>
    </ControlTemplate></Setter.Value></Setter>
  </Style>

  <Style x:Key='K.Button' TargetType='Button'>
    <Setter Property='FocusVisualStyle' Value='{StaticResource K.Focus}'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='FontFamily' Value='{DynamicResource K.WideFont}'/>
    <Setter Property='FontWeight' Value='Bold'/>
    <Setter Property='FontSize' Value='14'/>
    <Setter Property='Height' Value='40'/>
    <Setter Property='MinWidth' Value='96'/>
    <Setter Property='Padding' Value='20,0'/>
    <Setter Property='Margin' Value='8,0,0,0'/>
    <Setter Property='HorizontalContentAlignment' Value='Center'/>
    <Setter Property='Foreground' Value='{DynamicResource K.Text}'/>
    <Setter Property='Background' Value='Transparent'/>
    <Setter Property='BorderBrush' Value='{DynamicResource K.Muted}'/>
    <Setter Property='BorderThickness' Value='2'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='Button'>
        <Border x:Name='b' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}'
                BorderThickness='{TemplateBinding BorderThickness}' CornerRadius='2' Padding='{TemplateBinding Padding}'
                SnapsToDevicePixels='True'>
          <ContentPresenter HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}'
                            VerticalAlignment='{TemplateBinding VerticalContentAlignment}' RecognizesAccessKey='False'/>
        </Border>
        <ControlTemplate.Triggers>
          <Trigger Property='IsPressed' Value='True'><Setter TargetName='b' Property='Opacity' Value='0.82'/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value></Setter>
    <Setter Property='VerticalContentAlignment' Value='Center'/>
    <Style.Triggers>
      <Trigger Property='IsMouseOver' Value='True'>
        <Setter Property='Background' Value='{DynamicResource K.Text}'/>
        <Setter Property='BorderBrush' Value='{DynamicResource K.Text}'/>
        <Setter Property='Foreground' Value='{DynamicResource K.Base}'/>
      </Trigger>
      <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.4'/></Trigger>
    </Style.Triggers>
  </Style>

  <Style x:Key='K.Primary' TargetType='Button' BasedOn='{StaticResource K.Button}'>
    <Setter Property='Background' Value='{DynamicResource K.Brand}'/>
    <Setter Property='Foreground' Value='{DynamicResource K.OnBrand}'/>
    <Setter Property='BorderThickness' Value='0'/>
    <Setter Property='MinWidth' Value='120'/>
    <Style.Triggers>
      <Trigger Property='IsMouseOver' Value='True'>
        <Setter Property='Background' Value='{DynamicResource K.Text}'/>
        <Setter Property='Foreground' Value='{DynamicResource K.Base}'/>
      </Trigger>
      <Trigger Property='IsEnabled' Value='False'>
        <Setter Property='Opacity' Value='1'/>
        <Setter Property='Background' Value='{DynamicResource K.Raised}'/>
        <Setter Property='Foreground' Value='{DynamicResource K.Disabled}'/>
      </Trigger>
    </Style.Triggers>
  </Style>

  <Style x:Key='K.Quiet' TargetType='Button' BasedOn='{StaticResource K.Button}'>
    <Setter Property='BorderThickness' Value='0'/>
    <Setter Property='MinWidth' Value='0'/>
    <Setter Property='Padding' Value='14,0'/>
    <Setter Property='Foreground' Value='{DynamicResource K.Muted}'/>
    <Style.Triggers>
      <Trigger Property='IsMouseOver' Value='True'>
        <Setter Property='Background' Value='{DynamicResource K.Hover}'/>
        <Setter Property='Foreground' Value='{DynamicResource K.Text}'/>
      </Trigger>
    </Style.Triggers>
  </Style>

  <Style x:Key='K.Link' TargetType='Button' BasedOn='{StaticResource K.Quiet}'>
    <Setter Property='FontFamily' Value='{DynamicResource K.SansFont}'/>
    <Setter Property='FontWeight' Value='SemiBold'/>
    <Setter Property='FontSize' Value='13.5'/>
    <Setter Property='Height' Value='28'/>
    <Setter Property='Padding' Value='0'/>
    <Setter Property='Margin' Value='0'/>
    <Setter Property='Foreground' Value='{DynamicResource K.Text}'/>
    <Style.Triggers>
      <Trigger Property='IsMouseOver' Value='True'>
        <Setter Property='Background' Value='Transparent'/>
        <Setter Property='Foreground' Value='{DynamicResource K.Accent}'/>
      </Trigger>
    </Style.Triggers>
  </Style>

  <Style x:Key='K.Caption' TargetType='Button' BasedOn='{StaticResource K.Quiet}'>
    <Setter Property='FontFamily' Value='{DynamicResource K.IconFont}'/>
    <Setter Property='FontWeight' Value='Normal'/>
    <Setter Property='FontSize' Value='10'/>
    <Setter Property='Width' Value='46'/>
    <Setter Property='Height' Value='40'/>
    <Setter Property='Margin' Value='0'/>
    <Setter Property='Padding' Value='0'/>
  </Style>
  <Style x:Key='K.CaptionClose' TargetType='Button' BasedOn='{StaticResource K.Caption}'>
    <Style.Triggers>
      <Trigger Property='IsMouseOver' Value='True'>
        <Setter Property='Background' Value='{DynamicResource K.Close}'/>
        <Setter Property='Foreground' Value='White'/>
      </Trigger>
    </Style.Triggers>
  </Style>

  <Style x:Key='K.Tab' TargetType='Button' BasedOn='{StaticResource K.Quiet}'>
    <Setter Property='FontFamily' Value='{DynamicResource K.SansFont}'/>
    <Setter Property='FontWeight' Value='SemiBold'/>
    <Setter Property='FontSize' Value='13.5'/>
    <Setter Property='Height' Value='34'/>
    <Setter Property='Padding' Value='0,0,0,0'/>
    <Setter Property='Margin' Value='0,0,22,0'/>
    <Setter Property='BorderThickness' Value='0,0,0,2'/>
    <Setter Property='BorderBrush' Value='Transparent'/>
    <Style.Triggers>
      <Trigger Property='IsMouseOver' Value='True'><Setter Property='Background' Value='Transparent'/></Trigger>
      <Trigger Property='Tag' Value='on'>
        <Setter Property='Foreground' Value='{DynamicResource K.Text}'/>
        <Setter Property='BorderBrush' Value='{DynamicResource K.Accent}'/>
      </Trigger>
    </Style.Triggers>
  </Style>

  <!-- A row in the style of the in-game menu: the accent bar marks the row under the pointer or the focus. -->
  <Style x:Key='K.Action' TargetType='Button'>
    <Setter Property='FocusVisualStyle' Value='{StaticResource K.Focus}'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='Foreground' Value='{DynamicResource K.Text}'/>
    <Setter Property='Background' Value='{DynamicResource K.Raised}'/>
    <Setter Property='HorizontalContentAlignment' Value='Stretch'/>
    <Setter Property='Padding' Value='18,13,14,13'/>
    <Setter Property='Margin' Value='0,0,0,2'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='Button'>
        <Grid Background='{TemplateBinding Background}' SnapsToDevicePixels='True'>
          <Rectangle x:Name='bar' Width='3' HorizontalAlignment='Left' Fill='{DynamicResource K.Accent}' Visibility='Hidden'/>
          <ContentPresenter Margin='{TemplateBinding Padding}' HorizontalAlignment='Stretch' VerticalAlignment='Center' RecognizesAccessKey='False'/>
        </Grid>
        <ControlTemplate.Triggers>
          <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='bar' Property='Visibility' Value='Visible'/></Trigger>
          <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='bar' Property='Visibility' Value='Visible'/></Trigger>
          <Trigger Property='Tag' Value='on'><Setter TargetName='bar' Property='Visibility' Value='Visible'/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value></Setter>
    <Style.Triggers>
      <Trigger Property='IsMouseOver' Value='True'><Setter Property='Background' Value='{DynamicResource K.Hover}'/></Trigger>
      <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.45'/></Trigger>
    </Style.Triggers>
  </Style>

  <Style x:Key='K.Check' TargetType='CheckBox'>
    <Setter Property='FocusVisualStyle' Value='{StaticResource K.Focus}'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='Foreground' Value='{DynamicResource K.Text}'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='CheckBox'>
        <Grid Background='Transparent'>
          <Grid.ColumnDefinitions><ColumnDefinition Width='Auto'/><ColumnDefinition Width='*'/></Grid.ColumnDefinitions>
          <Border x:Name='box' Width='18' Height='18' CornerRadius='2' BorderThickness='2' VerticalAlignment='Top' Margin='0,1,0,0'
                  BorderBrush='{DynamicResource K.Faint}' Background='Transparent' SnapsToDevicePixels='True'>
            <Grid>
              <TextBlock x:Name='tick' Text='&#xE73E;' FontFamily='{DynamicResource K.IconFont}' FontSize='11' FontWeight='Bold'
                         Foreground='{DynamicResource K.OnBrand}' HorizontalAlignment='Center' VerticalAlignment='Center' Visibility='Hidden'/>
              <Rectangle x:Name='dash' Width='8' Height='2' Fill='{DynamicResource K.Accent}' Visibility='Hidden'/>
            </Grid>
          </Border>
          <ContentPresenter Grid.Column='1' Margin='12,0,0,0' VerticalAlignment='Top' RecognizesAccessKey='False'/>
        </Grid>
        <ControlTemplate.Triggers>
          <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='box' Property='BorderBrush' Value='{DynamicResource K.Text}'/></Trigger>
          <Trigger Property='IsChecked' Value='True'>
            <Setter TargetName='box' Property='Background' Value='{DynamicResource K.Accent}'/>
            <Setter TargetName='box' Property='BorderBrush' Value='{DynamicResource K.Accent}'/>
            <Setter TargetName='tick' Property='Visibility' Value='Visible'/>
          </Trigger>
          <Trigger Property='IsChecked' Value='{x:Null}'>
            <Setter TargetName='box' Property='BorderBrush' Value='{DynamicResource K.Accent}'/>
            <Setter TargetName='dash' Property='Visibility' Value='Visible'/>
          </Trigger>
          <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.45'/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value></Setter>
  </Style>

  <!-- On and off as the menu draws its toggles: square, the knob moves. A dash in the middle means mixed. -->
  <Style x:Key='K.Toggle' TargetType='CheckBox'>
    <Setter Property='FocusVisualStyle' Value='{StaticResource K.Focus}'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='Foreground' Value='{DynamicResource K.Text}'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='CheckBox'>
        <Grid Background='Transparent'>
          <Grid.ColumnDefinitions><ColumnDefinition Width='Auto'/><ColumnDefinition Width='*'/></Grid.ColumnDefinitions>
          <Border x:Name='track' Width='38' Height='20' CornerRadius='2' BorderThickness='2' VerticalAlignment='Top' Margin='0,0,0,0'
                  BorderBrush='{DynamicResource K.Faint}' Background='Transparent' SnapsToDevicePixels='True'>
            <Rectangle x:Name='knob' Width='10' Height='10' Margin='3,0' HorizontalAlignment='Left' Fill='{DynamicResource K.Muted}'/>
          </Border>
          <ContentPresenter Grid.Column='1' Margin='14,0,0,0' VerticalAlignment='Top' RecognizesAccessKey='False'/>
        </Grid>
        <ControlTemplate.Triggers>
          <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='track' Property='BorderBrush' Value='{DynamicResource K.Text}'/></Trigger>
          <Trigger Property='IsChecked' Value='True'>
            <Setter TargetName='track' Property='Background' Value='{DynamicResource K.Accent}'/>
            <Setter TargetName='track' Property='BorderBrush' Value='{DynamicResource K.Accent}'/>
            <Setter TargetName='knob' Property='HorizontalAlignment' Value='Right'/>
            <Setter TargetName='knob' Property='Fill' Value='{DynamicResource K.OnBrand}'/>
          </Trigger>
          <Trigger Property='IsChecked' Value='{x:Null}'>
            <Setter TargetName='track' Property='BorderBrush' Value='{DynamicResource K.Accent}'/>
            <Setter TargetName='knob' Property='HorizontalAlignment' Value='Center'/>
            <Setter TargetName='knob' Property='Height' Value='2'/>
            <Setter TargetName='knob' Property='Fill' Value='{DynamicResource K.Accent}'/>
          </Trigger>
          <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.45'/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value></Setter>
  </Style>

  <!-- A selectable row: an emulator, a copy to update. Checked rows carry the menu's selection bar. -->
  <Style x:Key='K.Select' TargetType='CheckBox'>
    <Setter Property='FocusVisualStyle' Value='{StaticResource K.Focus}'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='Foreground' Value='{DynamicResource K.Text}'/>
    <Setter Property='Background' Value='{DynamicResource K.Raised}'/>
    <Setter Property='HorizontalContentAlignment' Value='Stretch'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='CheckBox'>
        <Grid x:Name='row' Background='{TemplateBinding Background}' SnapsToDevicePixels='True'>
          <Grid.ColumnDefinitions><ColumnDefinition Width='Auto'/><ColumnDefinition Width='*'/></Grid.ColumnDefinitions>
          <Rectangle x:Name='bar' Width='3' HorizontalAlignment='Left' Fill='{DynamicResource K.Accent}' Visibility='Hidden' Grid.ColumnSpan='2'/>
          <Border x:Name='box' Width='18' Height='18' CornerRadius='2' BorderThickness='2' VerticalAlignment='Top' Margin='18,14,0,0'
                  BorderBrush='{DynamicResource K.Faint}' Background='Transparent'>
            <TextBlock x:Name='tick' Text='&#xE73E;' FontFamily='{DynamicResource K.IconFont}' FontSize='11' FontWeight='Bold'
                       Foreground='{DynamicResource K.OnBrand}' HorizontalAlignment='Center' VerticalAlignment='Center' Visibility='Hidden'/>
          </Border>
          <ContentPresenter Grid.Column='1' Margin='14,11,16,11' RecognizesAccessKey='False'/>
        </Grid>
        <ControlTemplate.Triggers>
          <Trigger Property='IsMouseOver' Value='True'>
            <Setter TargetName='row' Property='Background' Value='{DynamicResource K.Hover}'/>
            <Setter TargetName='box' Property='BorderBrush' Value='{DynamicResource K.Text}'/>
          </Trigger>
          <Trigger Property='IsChecked' Value='True'>
            <Setter TargetName='bar' Property='Visibility' Value='Visible'/>
            <Setter TargetName='box' Property='Background' Value='{DynamicResource K.Accent}'/>
            <Setter TargetName='box' Property='BorderBrush' Value='{DynamicResource K.Accent}'/>
            <Setter TargetName='tick' Property='Visibility' Value='Visible'/>
          </Trigger>
          <MultiTrigger>
            <MultiTrigger.Conditions>
              <Condition Property='IsChecked' Value='True'/><Condition Property='IsMouseOver' Value='False'/>
            </MultiTrigger.Conditions>
            <Setter TargetName='row' Property='Background' Value='{DynamicResource K.Tint}'/>
          </MultiTrigger>
          <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.45'/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value></Setter>
  </Style>

  <Style x:Key='K.Field' TargetType='TextBox'>
    <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
    <Setter Property='Foreground' Value='{DynamicResource K.Text}'/>
    <Setter Property='CaretBrush' Value='{DynamicResource K.Text}'/>
    <Setter Property='SelectionBrush' Value='{DynamicResource K.Accent}'/>
    <Setter Property='Background' Value='{DynamicResource K.Base}'/>
    <Setter Property='BorderBrush' Value='{DynamicResource K.Line}'/>
    <Setter Property='BorderThickness' Value='2'/>
    <Setter Property='Padding' Value='10,0'/>
    <Setter Property='Height' Value='40'/>
    <Setter Property='VerticalContentAlignment' Value='Center'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='TextBox'>
        <Border x:Name='b' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}'
                BorderThickness='{TemplateBinding BorderThickness}' CornerRadius='2' SnapsToDevicePixels='True'>
          <Grid>
            <TextBlock x:Name='hint' Text='{TemplateBinding Tag}' Foreground='{DynamicResource K.Faint}' Margin='{TemplateBinding Padding}'
                       Padding='2,0' VerticalAlignment='{TemplateBinding VerticalContentAlignment}' Visibility='Hidden' IsHitTestVisible='False'/>
            <ScrollViewer x:Name='PART_ContentHost' Margin='{TemplateBinding Padding}' VerticalAlignment='{TemplateBinding VerticalContentAlignment}'/>
          </Grid>
        </Border>
        <ControlTemplate.Triggers>
          <Trigger Property='Text' Value=''><Setter TargetName='hint' Property='Visibility' Value='Visible'/></Trigger>
          <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='BorderBrush' Value='{DynamicResource K.Faint}'/></Trigger>
          <Trigger Property='IsKeyboardFocusWithin' Value='True'><Setter TargetName='b' Property='BorderBrush' Value='{DynamicResource K.Accent}'/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value></Setter>
  </Style>

  <Style TargetType='ScrollBar'>
    <Style.Triggers>
      <Trigger Property='Orientation' Value='Horizontal'>
        <Setter Property='Width' Value='Auto'/>
        <Setter Property='MinWidth' Value='0'/>
        <Setter Property='Height' Value='10'/>
        <Setter Property='MinHeight' Value='10'/>
        <Setter Property='Template'><Setter.Value>
          <ControlTemplate TargetType='ScrollBar'>
            <Track x:Name='PART_Track'>
              <Track.DecreaseRepeatButton><RepeatButton Command='ScrollBar.PageLeftCommand' Opacity='0' Focusable='False'/></Track.DecreaseRepeatButton>
              <Track.IncreaseRepeatButton><RepeatButton Command='ScrollBar.PageRightCommand' Opacity='0' Focusable='False'/></Track.IncreaseRepeatButton>
              <Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType='Thumb'>
                <Border Background='{DynamicResource K.Faint}' Opacity='0.55' Margin='0,3' MinWidth='24'/>
              </ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
            </Track>
          </ControlTemplate>
        </Setter.Value></Setter>
      </Trigger>
    </Style.Triggers>
    <Setter Property='Width' Value='10'/>
    <Setter Property='MinWidth' Value='10'/>
    <Setter Property='Background' Value='Transparent'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='ScrollBar'>
        <Track x:Name='PART_Track' IsDirectionReversed='True'>
          <Track.DecreaseRepeatButton><RepeatButton Command='ScrollBar.PageUpCommand' Opacity='0' Focusable='False'/></Track.DecreaseRepeatButton>
          <Track.IncreaseRepeatButton><RepeatButton Command='ScrollBar.PageDownCommand' Opacity='0' Focusable='False'/></Track.IncreaseRepeatButton>
          <Track.Thumb>
            <Thumb>
              <Thumb.Template><ControlTemplate TargetType='Thumb'>
                <Border x:Name='t' Background='{DynamicResource K.Faint}' Opacity='0.55' Margin='3,0' MinHeight='24'/>
                <ControlTemplate.Triggers>
                  <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='t' Property='Opacity' Value='1'/></Trigger>
                  <Trigger Property='IsDragging' Value='True'><Setter TargetName='t' Property='Opacity' Value='1'/></Trigger>
                </ControlTemplate.Triggers>
              </ControlTemplate></Thumb.Template>
            </Thumb>
          </Track.Thumb>
        </Track>
      </ControlTemplate>
    </Setter.Value></Setter>
  </Style>

  <Style x:Key='K.Progress' TargetType='ProgressBar'>
    <Setter Property='Height' Value='6'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='ProgressBar'>
        <Grid x:Name='PART_Track' Background='{DynamicResource K.Raised}' ClipToBounds='True' SnapsToDevicePixels='True'>
          <Border x:Name='PART_Indicator' HorizontalAlignment='Left' Background='{DynamicResource K.Brand}'/>
          <Border x:Name='run' Width='120' HorizontalAlignment='Left' Background='{DynamicResource K.Brand}' Visibility='Collapsed'>
            <Border.RenderTransform><TranslateTransform x:Name='move' X='-120'/></Border.RenderTransform>
          </Border>
        </Grid>
        <ControlTemplate.Triggers>
          <Trigger Property='IsIndeterminate' Value='True'>
            <Setter TargetName='PART_Indicator' Property='Visibility' Value='Collapsed'/>
            <Setter TargetName='run' Property='Visibility' Value='Visible'/>
            <Trigger.EnterActions>
              <BeginStoryboard><Storyboard RepeatBehavior='Forever'>
                <DoubleAnimation Storyboard.TargetName='move' Storyboard.TargetProperty='X' From='-120' To='620' Duration='0:0:1.4'>
                  <DoubleAnimation.EasingFunction><SineEase EasingMode='EaseInOut'/></DoubleAnimation.EasingFunction>
                </DoubleAnimation>
              </Storyboard></BeginStoryboard>
            </Trigger.EnterActions>
          </Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value></Setter>
  </Style>

  <Style TargetType='ToolTip'>
    <Setter Property='Foreground' Value='{DynamicResource K.Text}'/>
    <Setter Property='Background' Value='{DynamicResource K.Raised}'/>
    <Setter Property='BorderBrush' Value='{DynamicResource K.Line}'/>
    <Setter Property='FontFamily' Value='{DynamicResource K.SansFont}'/>
    <Setter Property='Padding' Value='10,6'/>
  </Style>
</ResourceDictionary>";
    }

    // Glyphs from Segoe Fluent Icons (Windows 11) and Segoe MDL2 Assets (Windows 10): one icon family, one weight.
    static class Glyph
    {
        public const string Check = "\uE73E", Chevron = "\uE76C", Back = "\uE72B", Close = "\uE8BB", Minimize = "\uE921",
                            Folder = "\uE8B7", Add = "\uE710", Refresh = "\uE72C", Warning = "\uE7BA", Info = "\uE946",
                            Remove = "\uE711", Help = "\uE897", Open = "\uE8A7", Upload = "\uE898", Done = "\uE930",
                            Pause = "\uE769", Play = "\uE768", Download = "\uE896";
    }
}
