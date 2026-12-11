using System.Windows.Markup;
using System.Windows.Controls.Primitives;
using SkyChatRecorder.Core.Models;

namespace SkyChatRecorder.UI;

public sealed class TimelineList : ListBox
{
    private readonly AppController controller;
    private readonly bool compact;
    private ScrollViewer? viewer;
    private bool follow = true, scrollScheduled;

    public TimelineList(AppController controller, bool compact = false)
    {
        this.controller = controller;
        this.compact = compact;

        if (UiHelpers.FindStyle("SkyListBox") is Style lbStyle) Style = lbStyle;
        if (UiHelpers.FindStyle("TimelineListBoxItem") is Style itemStyle) ItemContainerStyle = itemStyle;

        Background = Brushes.Transparent;
        SetResourceReference(ForegroundProperty, "InkPrimary");
        BorderThickness = new Thickness(0);
        ItemsSource = compact?controller.View.Rows:controller.View.WorkbenchRows;
        SelectionMode = SelectionMode.Extended;

        SetValue(VirtualizingPanel.IsVirtualizingProperty, true);
        SetValue(VirtualizingPanel.VirtualizationModeProperty, VirtualizationMode.Recycling);
        SetValue(ScrollViewer.CanContentScrollProperty, true);
        SetValue(ScrollViewer.HorizontalScrollBarVisibilityProperty, ScrollBarVisibility.Disabled);
        SetValue(ScrollViewer.VerticalScrollBarVisibilityProperty, ScrollBarVisibility.Auto);

        ItemTemplate = (DataTemplate)XamlReader.Parse(compact ? CompactTemplateXaml : WorkbenchTemplateXaml);

        AddHandler(Button.ClickEvent, new RoutedEventHandler(async (_, e) =>
        {
            if (e.OriginalSource is Button b && b.Tag is string action && b.DataContext is TimelineRow row)
            {
                e.Handled = true;
                if(Equals(Tag,"locked"))return;
                if(action=="speaker")
                {
                    ShowSpeakerMenu(b,row);
                    return;
                }
                if (action == "edit_toggle")
                {
                    BeginEditRow(row);
                    return;
                }
                if (action == "edit_done")
                {
                    await FinishEditRowAsync(row);
                    return;
                }
                try { await controller.EntryActionAsync(row, action); }
                catch { controller.Toast("记录操作失败"); }
            }
        }));

        MouseDoubleClick += (_, e) =>
        {
            if (Equals(Tag, "locked")) return;
            if (e.OriginalSource is DependencyObject d)
            {
                if (FindAncestor<Button>(d) != null || FindAncestor<TextBox>(d) != null) return;
                var item = FindAncestor<ListBoxItem>(d);
                if (item?.DataContext is TimelineRow row && row.Entry?.Status == EntryStatus.Done)
                {
                    e.Handled = true;
                    BeginEditRow(row);
                }
            }
        };

        AddHandler(TextBox.TextChangedEvent, new TextChangedEventHandler((_, e) =>
        {
            if (e.OriginalSource is TextBox box && box.Tag is string tag && tag == "edit" && box.IsKeyboardFocusWithin && box.DataContext is TimelineRow row)
                Dispatcher.BeginInvoke(new Action(() => controller.ScheduleEdit(row)), DispatcherPriority.Background);
        }));

        AddHandler(Keyboard.LostKeyboardFocusEvent, new KeyboardFocusChangedEventHandler(async (_, e) =>
        {
            if (e.OriginalSource is TextBox box && box.Tag is string tag && tag == "edit" && box.DataContext is TimelineRow row)
            {
                await FinishEditRowAsync(row);
            }
        }));

        PreviewKeyDown += async (_, e) =>
        {
            if (e.OriginalSource is TextBox box && box.Tag is string tag && tag == "edit" && box.DataContext is TimelineRow row)
            {
                if (e.Key == Key.Enter && !Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
                {
                    e.Handled = true;
                    await FinishEditRowAsync(row);
                    Focus();
                    return;
                }
                if (e.Key == Key.Escape)
                {
                    e.Handled = true;
                    await FinishEditRowAsync(row);
                    Focus();
                    return;
                }
                return;
            }
            if(!compact&&e.Key==Key.A&&Keyboard.Modifiers.HasFlag(ModifierKeys.Control)&&e.OriginalSource is not TextBox)
            {
                e.Handled=true;SelectVisibleCompleted();return;
            }
            if (e.Key == Key.C && Keyboard.Modifiers.HasFlag(ModifierKeys.Control) && e.OriginalSource is not TextBox)
            {
                e.Handled = true;
                var entries = SelectedItems.OfType<TimelineRow>().Where(r => r.Entry != null).Select(r => r.Entry!).ToArray();
                if (entries.Length > 0) await controller.CopyEntriesAsync(entries);
            }
        };

        Loaded += (_, _) =>
        {
            viewer = Find<ScrollViewer>(this);
            if (viewer != null)
            {
                viewer.ScrollChanged += (_, e) =>
                {
                    if (e.ExtentHeightChange == 0 && e.VerticalChange != 0)
                        follow = viewer.ScrollableHeight - viewer.VerticalOffset <= 2;
                };
            }
        };

        (compact?controller.View.Rows:controller.View.WorkbenchRows).CollectionChanged += (_, _) =>
        {
            if (!follow || scrollScheduled) return;
            scrollScheduled = true;
            Dispatcher.BeginInvoke(new Action(() =>
            {
                scrollScheduled = false;
                if (follow) viewer?.ScrollToEnd();
            }), DispatcherPriority.Loaded);
        };
    }

    public ChatEntry[] SelectedCompletedEntries()=>SelectedItems.OfType<TimelineRow>()
        .Select(r=>r.Entry).OfType<ChatEntry>().Where(e=>e.Status==EntryStatus.Done).ToArray();

    public void SelectVisibleCompleted()
    {
        if(Equals(Tag,"locked"))return;
        SetSelectedItems(Items.OfType<TimelineRow>().Where(r=>r.Entry?.Status==EntryStatus.Done).ToArray());
    }

    private void ShowSpeakerMenu(Button anchor,TimelineRow row)
    {
        if(Equals(Tag,"locked")||row.Entry is not ChatEntry entry||entry.Status!=EntryStatus.Done||
           controller.View.SessionId!=entry.SessionId)return;
        var menu=new ContextMenu{PlacementTarget=anchor,Placement=PlacementMode.Bottom,StaysOpen=false};
        menu.SetResourceReference(Control.BackgroundProperty,"BgSurface");
        menu.SetResourceReference(Control.ForegroundProperty,"InkPrimary");
        menu.SetResourceReference(Control.BorderBrushProperty,"BorderSubtle");
        foreach(var choice in controller.View.SpeakerOptions)
        {
            var item=new MenuItem{Header=choice.Label,IsCheckable=true,IsChecked=choice.Matches(entry)};
            item.SetResourceReference(Control.ForegroundProperty,"InkPrimary");
            item.Click+=async (_,_)=>{
                try{await controller.AssignSpeakersAsync(entry.SessionId,new[]{entry.Id},choice);}
                catch(ArgumentException e){controller.Toast(e.Message);}
                catch{controller.Toast("记录标注失败");}
            };
            menu.Items.Add(item);
        }
        menu.Items.Add(new Separator());
        var manage=new MenuItem{Header="管理发言方…"};
        manage.SetResourceReference(Control.ForegroundProperty,"InkPrimary");
        manage.Click+=async (_,_)=>{try{await controller.ManageSpeakersAsync();}catch{controller.Toast("无法打开管理发言方");}};
        menu.Items.Add(manage);
        menu.IsOpen=true;
    }

    private void BeginEditRow(TimelineRow row)
    {
        if (Equals(Tag, "locked") || row.Entry?.Status != EntryStatus.Done) return;
        row.IsEditing = true;
        Dispatcher.BeginInvoke(new Action(() =>
        {
            if (ItemContainerGenerator.ContainerFromItem(row) is DependencyObject container)
            {
                var box = FindByTag<TextBox>(container, "edit");
                if (box != null)
                {
                    box.Focus();
                    box.CaretIndex = box.Text.Length;
                }
            }
        }), DispatcherPriority.Input);
    }

    private async Task FinishEditRowAsync(TimelineRow row)
    {
        await controller.CommitEditAsync(row);
        row.IsEditing = false;
    }

    public static T? Find<T>(DependencyObject d) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(d); i++)
        {
            var child = VisualTreeHelper.GetChild(d, i);
            if (child is T found) return found;
            var sub = Find<T>(child);
            if (sub != null) return sub;
        }
        return null;
    }

    private static T? FindByTag<T>(DependencyObject d, string tag) where T : FrameworkElement
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(d); i++)
        {
            var child = VisualTreeHelper.GetChild(d, i);
            if (child is T found && Equals(found.Tag, tag)) return found;
            var sub = FindByTag<T>(child, tag);
            if (sub != null) return sub;
        }
        return null;
    }

    private static T? FindAncestor<T>(DependencyObject? d) where T : DependencyObject
    {
        while (d != null)
        {
            if (d is T found) return found;
            d = VisualTreeHelper.GetParent(d);
        }
        return null;
    }

    private const string WorkbenchTemplateXaml = """
<DataTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
  <Grid Margin="14,2,14,2">

    <!-- Date Divider -->
    <Grid Visibility="{Binding DateVisibility}" Margin="0,12,0,8">
      <Grid.ColumnDefinitions>
        <ColumnDefinition Width="*"/>
        <ColumnDefinition Width="Auto"/>
        <ColumnDefinition Width="*"/>
      </Grid.ColumnDefinitions>
      <Border Grid.Column="0" Height="1" Background="{DynamicResource BorderSubtle}" VerticalAlignment="Center" Margin="0,0,12,0"/>
      <Border Grid.Column="1" Background="{DynamicResource BgSurface}" BorderBrush="{DynamicResource BorderSubtle}" BorderThickness="1" CornerRadius="10" Padding="11,3">
        <TextBlock Text="{Binding Label}" FontSize="11" FontWeight="SemiBold" Foreground="{DynamicResource InkSecondary}" TextWrapping="NoWrap"/>
      </Border>
      <Border Grid.Column="2" Height="1" Background="{DynamicResource BorderSubtle}" VerticalAlignment="Center" Margin="12,0,0,0"/>
    </Grid>

    <!-- Soft-Collapsed Duplicate Group Pill -->
    <Button Tag="group" Visibility="{Binding GroupVisibility}" Margin="0,4" Cursor="Hand" FocusVisualStyle="{x:Null}">
      <Button.Template>
        <ControlTemplate TargetType="Button">
          <Border x:Name="GBd" Background="{DynamicResource BgGroupPill}" BorderBrush="{DynamicResource BorderGroupPill}" BorderThickness="1" CornerRadius="8" Padding="12,7">
            <StackPanel Orientation="Horizontal">
              <Ellipse Width="6" Height="6" Fill="{DynamicResource AccentAmber}" VerticalAlignment="Center" Margin="0,0,8,0"/>
              <TextBlock Text="{Binding Label}" FontSize="12" Foreground="{DynamicResource FgGroupPill}" TextWrapping="Wrap"/>
            </StackPanel>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property="IsMouseOver" Value="True">
              <Setter TargetName="GBd" Property="Background" Value="{DynamicResource BgGroupPillHover}"/>
              <Setter TargetName="GBd" Property="BorderBrush" Value="{DynamicResource AccentAmberBorder}"/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Button.Template>
    </Button>

    <!-- Chat Entry Card -->
    <Border x:Name="Card" Visibility="{Binding EntryVisibility}" CornerRadius="9" Margin="0,3"
            BorderThickness="1" SnapsToDevicePixels="True">
      <Border.Style>
        <Style TargetType="Border">
          <Setter Property="Background" Value="{DynamicResource BgCard}"/>
          <Setter Property="BorderBrush" Value="{DynamicResource BorderCard}"/>
          <Style.Triggers>
            <DataTrigger Binding="{Binding StatusKind}" Value="error">
              <Setter Property="Background" Value="{DynamicResource BgCardError}"/>
              <Setter Property="BorderBrush" Value="{DynamicResource BorderCardError}"/>
            </DataTrigger>
            <DataTrigger Binding="{Binding StatusKind}" Value="interrupted">
              <Setter Property="Background" Value="{DynamicResource BgCardInterrupted}"/>
              <Setter Property="BorderBrush" Value="{DynamicResource BorderCardInterrupted}"/>
            </DataTrigger>
            <DataTrigger Binding="{Binding StatusKind}" Value="duplicate">
              <Setter Property="Background" Value="{DynamicResource BgCardDuplicate}"/>
              <Setter Property="BorderBrush" Value="{DynamicResource BorderCardDuplicate}"/>
            </DataTrigger>
            <Trigger Property="IsMouseOver" Value="True">
              <Setter Property="Background" Value="{DynamicResource BgCardHover}"/>
              <Setter Property="BorderBrush" Value="{DynamicResource BorderCardHover}"/>
            </Trigger>
            <DataTrigger Binding="{Binding IsSelected, RelativeSource={RelativeSource AncestorType=ListBoxItem}}" Value="True">
              <Setter Property="Background" Value="{DynamicResource BgCardSelected}"/>
              <Setter Property="BorderBrush" Value="{DynamicResource BorderAccent}"/>
            </DataTrigger>
          </Style.Triggers>
        </Style>
      </Border.Style>

      <Grid>
        <Grid.ColumnDefinitions>
          <ColumnDefinition Width="3"/>
          <ColumnDefinition Width="*"/>
        </Grid.ColumnDefinitions>

        <!-- Semantic Accent Strip -->
        <Border Grid.Column="0" CornerRadius="9,0,0,9">
          <Border.Style>
            <Style TargetType="Border">
              <Setter Property="Background" Value="{DynamicResource StripManual}"/>
              <Style.Triggers>
                <DataTrigger Binding="{Binding Source}" Value="剪贴板">
                  <Setter Property="Background" Value="{DynamicResource AccentMint}"/>
                </DataTrigger>
                <DataTrigger Binding="{Binding Source}" Value="识图">
                  <Setter Property="Background" Value="{DynamicResource AccentLavender}"/>
                </DataTrigger>
                <DataTrigger Binding="{Binding StatusKind}" Value="error">
                  <Setter Property="Background" Value="{DynamicResource AccentRose}"/>
                </DataTrigger>
                <DataTrigger Binding="{Binding StatusKind}" Value="interrupted">
                  <Setter Property="Background" Value="{DynamicResource AccentAmber}"/>
                </DataTrigger>
                <DataTrigger Binding="{Binding StatusKind}" Value="low">
                  <Setter Property="Background" Value="{DynamicResource AccentAmber}"/>
                </DataTrigger>
                <DataTrigger Binding="{Binding StatusKind}" Value="pending">
                  <Setter Property="Background" Value="{DynamicResource AccentSky}"/>
                </DataTrigger>
              </Style.Triggers>
            </Style>
          </Border.Style>
        </Border>

        <StackPanel Grid.Column="1" Margin="12,9,12,10">

          <!-- Header Row -->
          <Grid>
            <Grid.ColumnDefinitions>
              <ColumnDefinition Width="*"/>
              <ColumnDefinition Width="Auto"/>
            </Grid.ColumnDefinitions>

            <WrapPanel Grid.Column="0" VerticalAlignment="Center">
              <TextBlock Text="{Binding Time}" FontFamily="Cascadia Mono, Consolas, Segoe UI" FontSize="11.5"
                         Foreground="{DynamicResource InkMuted}" VerticalAlignment="Center" Margin="0,0,8,0"/>

              <!-- Source Chip -->
              <Border CornerRadius="4" Padding="6,1.5" Margin="0,0,6,0" VerticalAlignment="Center">
                <Border.Style>
                  <Style TargetType="Border">
                    <Setter Property="Background" Value="{DynamicResource BgSourceManual}"/>
                    <Style.Triggers>
                      <DataTrigger Binding="{Binding Source}" Value="剪贴板">
                        <Setter Property="Background" Value="{DynamicResource AccentMintDim}"/>
                      </DataTrigger>
                      <DataTrigger Binding="{Binding Source}" Value="识图">
                        <Setter Property="Background" Value="{DynamicResource AccentLavenderDim}"/>
                      </DataTrigger>
                    </Style.Triggers>
                  </Style>
                </Border.Style>
                <TextBlock Text="{Binding Source}" FontSize="10.5" FontWeight="SemiBold" TextWrapping="NoWrap">
                  <TextBlock.Style>
                    <Style TargetType="TextBlock">
                      <Setter Property="Foreground" Value="{DynamicResource FgSourceManual}"/>
                      <Style.Triggers>
                        <DataTrigger Binding="{Binding Source}" Value="剪贴板">
                          <Setter Property="Foreground" Value="{DynamicResource AccentMint}"/>
                        </DataTrigger>
                        <DataTrigger Binding="{Binding Source}" Value="识图">
                          <Setter Property="Foreground" Value="{DynamicResource AccentLavender}"/>
                        </DataTrigger>
                      </Style.Triggers>
                    </Style>
                  </TextBlock.Style>
                </TextBlock>
              </Border>

              <!-- Clickable Speaker Chip -->
              <Button Tag="speaker" Visibility="{Binding TextVisibility}" Cursor="Hand" VerticalAlignment="Center"
                      Margin="0,0,6,0" ToolTip="选择发言方（含自定义）" FocusVisualStyle="{x:Null}">
                <Button.Template>
                  <ControlTemplate TargetType="Button">
                    <Border x:Name="SBd" CornerRadius="4" Padding="6,1.5" BorderThickness="1">
                      <Border.Style>
                        <Style TargetType="Border">
                          <Setter Property="Background" Value="Transparent"/>
                          <Setter Property="BorderBrush" Value="{DynamicResource BorderDefault}"/>
                          <Style.Triggers>
                            <DataTrigger Binding="{Binding SpeakerKind}" Value="me">
                              <Setter Property="Background" Value="{DynamicResource AccentSkyDim}"/>
                              <Setter Property="BorderBrush" Value="{DynamicResource AccentSkyBorder}"/>
                            </DataTrigger>
                            <DataTrigger Binding="{Binding SpeakerKind}" Value="other">
                              <Setter Property="Background" Value="{DynamicResource AccentLavenderDim}"/>
                              <Setter Property="BorderBrush" Value="{DynamicResource AccentLavenderBorder}"/>
                            </DataTrigger>
                            <DataTrigger Binding="{Binding SpeakerKind}" Value="custom">
                              <Setter Property="Background" Value="{DynamicResource AccentMintDim}"/>
                              <Setter Property="BorderBrush" Value="{DynamicResource AccentMintBorder}"/>
                            </DataTrigger>
                          </Style.Triggers>
                        </Style>
                      </Border.Style>
                      <TextBlock Text="{Binding Speaker}" FontSize="10.5" FontWeight="SemiBold" TextWrapping="NoWrap">
                        <TextBlock.Style>
                          <Style TargetType="TextBlock">
                            <Setter Property="Foreground" Value="{DynamicResource InkMuted}"/>
                            <Style.Triggers>
                              <DataTrigger Binding="{Binding SpeakerKind}" Value="me">
                                <Setter Property="Foreground" Value="{DynamicResource AccentSky}"/>
                              </DataTrigger>
                              <DataTrigger Binding="{Binding SpeakerKind}" Value="other">
                                <Setter Property="Foreground" Value="{DynamicResource AccentLavender}"/>
                              </DataTrigger>
                              <DataTrigger Binding="{Binding SpeakerKind}" Value="custom">
                                <Setter Property="Foreground" Value="{DynamicResource AccentMint}"/>
                              </DataTrigger>
                            </Style.Triggers>
                          </Style>
                        </TextBlock.Style>
                      </TextBlock>
                    </Border>
                    <ControlTemplate.Triggers>
                      <Trigger Property="IsMouseOver" Value="True">
                        <Setter TargetName="SBd" Property="BorderBrush" Value="{DynamicResource AccentSky}"/>
                      </Trigger>
                    </ControlTemplate.Triggers>
                  </ControlTemplate>
                </Button.Template>
              </Button>

              <!-- UserPinned indicator -->
              <Border Visibility="{Binding PinnedVisibility}" Background="{DynamicResource AccentSkyDim}" CornerRadius="4" Padding="5,1.5" Margin="0,0,6,0" VerticalAlignment="Center"
                      ToolTip="已人工锁定：重算去重时不会自动折叠">
                <TextBlock Text="✦ 已锁定" FontSize="10" Foreground="{DynamicResource AccentSky}" TextWrapping="NoWrap"/>
              </Border>
            </WrapPanel>

            <!-- Hover / Selected Action Strip -->
            <StackPanel Grid.Column="1" Orientation="Horizontal" VerticalAlignment="Center">
              <StackPanel.Style>
                <Style TargetType="StackPanel">
                  <Setter Property="Opacity" Value="0"/>
                  <Style.Triggers>
                    <DataTrigger Binding="{Binding IsMouseOver, ElementName=Card}" Value="True">
                      <Setter Property="Opacity" Value="1"/>
                    </DataTrigger>
                    <DataTrigger Binding="{Binding IsSelected, RelativeSource={RelativeSource AncestorType=ListBoxItem}}" Value="True">
                      <Setter Property="Opacity" Value="1"/>
                    </DataTrigger>
                    <DataTrigger Binding="{Binding IsEditing}" Value="True">
                      <Setter Property="Opacity" Value="1"/>
                    </DataTrigger>
                  </Style.Triggers>
                </Style>
              </StackPanel.Style>
              <Button Tag="edit_toggle" Content="编辑" Visibility="{Binding ReadingTextVisibility}" Style="{DynamicResource MicroActionButton}"/>
              <Button Tag="edit_done" Content="完成" Visibility="{Binding EditingBoxVisibility}" Style="{DynamicResource MicroActionButton}" Foreground="{DynamicResource AccentSky}"/>
              <Button Tag="copy" Content="复制" Visibility="{Binding TextVisibility}" Style="{DynamicResource MicroActionButton}"/>
              <Button Tag="image" Content="看图" Visibility="{Binding ImageVisibility}" Style="{DynamicResource MicroActionButton}"/>
              <Button Tag="delete" Content="删除" Style="{DynamicResource DangerMicroButton}"/>
            </StackPanel>
          </Grid>

          <!-- Message Body: Reading View -->
          <TextBlock Text="{Binding DisplayText}" Visibility="{Binding ReadingTextVisibility}"
                     Foreground="{DynamicResource InkPrimary}" FontSize="13.8" LineHeight="21.5" TextWrapping="Wrap"
                     Margin="0,7,0,1" ToolTip="双击正文即可内联编辑"/>

          <!-- Message Body: Explicit Inline Edit Mode -->
          <StackPanel Visibility="{Binding EditingBoxVisibility}" Margin="0,7,0,2">
            <TextBox Tag="edit" Text="{Binding EditText, Mode=TwoWay, UpdateSourceTrigger=PropertyChanged}"
                     TextWrapping="Wrap" AcceptsReturn="True" MinHeight="38" Padding="9,7"/>
            <TextBlock Text="Enter 保存 · Shift+Enter 换行 · Esc 退出编辑（原始文本仍永久保留）"
                       FontSize="10.5" Foreground="{DynamicResource InkMuted}" Margin="2,4,0,0"/>
          </StackPanel>

          <!-- Original Evidence Strip -->
          <Border Visibility="{Binding OriginalVisibility}" Background="{DynamicResource BgOriginalStrip}" BorderBrush="{DynamicResource BorderSubtle}" BorderThickness="1"
                  CornerRadius="6" Padding="8,5" Margin="0,7,0,0">
            <StackPanel Orientation="Horizontal">
              <TextBlock Text="原始证据" FontSize="10.5" FontWeight="SemiBold" Foreground="{DynamicResource InkMuted}" Margin="0,0,8,0" VerticalAlignment="Top"/>
              <TextBlock Text="{Binding Original}" FontSize="11.5" Foreground="{DynamicResource InkSecondary}" TextWrapping="Wrap"/>
            </StackPanel>
          </Border>

          <!-- Status Banner + Always-Visible Recovery Actions -->
          <Border Visibility="{Binding InfoVisibility}" CornerRadius="6" Padding="9,6" Margin="0,7,0,0" BorderThickness="1">
            <Border.Style>
              <Style TargetType="Border">
                <Setter Property="Background" Value="{DynamicResource BgOriginalStrip}"/>
                <Setter Property="BorderBrush" Value="{DynamicResource BorderDefault}"/>
                <Style.Triggers>
                  <DataTrigger Binding="{Binding StatusKind}" Value="pending">
                    <Setter Property="Background" Value="{DynamicResource AccentSkyDim}"/>
                    <Setter Property="BorderBrush" Value="{DynamicResource AccentSkyBorder}"/>
                  </DataTrigger>
                  <DataTrigger Binding="{Binding StatusKind}" Value="error">
                    <Setter Property="Background" Value="{DynamicResource AccentRoseDim}"/>
                    <Setter Property="BorderBrush" Value="{DynamicResource AccentRoseBorder}"/>
                  </DataTrigger>
                  <DataTrigger Binding="{Binding StatusKind}" Value="interrupted">
                    <Setter Property="Background" Value="{DynamicResource AccentAmberDim}"/>
                    <Setter Property="BorderBrush" Value="{DynamicResource AccentAmberBorder}"/>
                  </DataTrigger>
                  <DataTrigger Binding="{Binding StatusKind}" Value="low">
                    <Setter Property="Background" Value="{DynamicResource AccentAmberDim}"/>
                    <Setter Property="BorderBrush" Value="{DynamicResource AccentAmberBorder}"/>
                  </DataTrigger>
                  <DataTrigger Binding="{Binding StatusKind}" Value="duplicate">
                    <Setter Property="Background" Value="{DynamicResource BgGroupPill}"/>
                    <Setter Property="BorderBrush" Value="{DynamicResource BorderGroupPill}"/>
                  </DataTrigger>
                </Style.Triggers>
              </Style>
            </Border.Style>

            <DockPanel>
              <WrapPanel DockPanel.Dock="Right" Visibility="{Binding RecoveryBarVisibility}" VerticalAlignment="Center" Margin="8,0,0,0">
                <Button Tag="restore" Content="恢复并锁定" Visibility="{Binding RestoreVisibility}" Style="{DynamicResource RecoveryPillButton}" Margin="3,0"/>
                <Button Tag="retry" Content="重试" Visibility="{Binding RetryVisibility}" Style="{DynamicResource RecoveryPillButton}" Margin="3,0"/>
                <Button Tag="full" Content="原图重试" Visibility="{Binding FullRetryVisibility}" Style="{DynamicResource SecondaryButton}" Padding="8,3.5" FontSize="11.5" Margin="3,0"/>
                <Button Tag="cancel" Content="取消任务" Visibility="{Binding CancelVisibility}" Style="{DynamicResource DangerMicroButton}" Margin="3,0"/>
              </WrapPanel>
              <TextBlock Text="{Binding Info}" FontSize="11.5" VerticalAlignment="Center" TextWrapping="Wrap">
                <TextBlock.Style>
                  <Style TargetType="TextBlock">
                    <Setter Property="Foreground" Value="{DynamicResource AccentAmber}"/>
                    <Style.Triggers>
                      <DataTrigger Binding="{Binding StatusKind}" Value="pending">
                        <Setter Property="Foreground" Value="{DynamicResource AccentSky}"/>
                      </DataTrigger>
                      <DataTrigger Binding="{Binding StatusKind}" Value="error">
                        <Setter Property="Foreground" Value="{DynamicResource AccentRose}"/>
                      </DataTrigger>
                    </Style.Triggers>
                  </Style>
                </TextBlock.Style>
              </TextBlock>
            </DockPanel>
          </Border>

        </StackPanel>
      </Grid>
    </Border>

  </Grid>
</DataTemplate>
""";

    private const string CompactTemplateXaml = """
<DataTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
  <Grid Margin="6,1.5">

    <!-- Compact Date Divider -->
    <Grid Visibility="{Binding DateVisibility}" Margin="0,6,0,4">
      <Grid.ColumnDefinitions>
        <ColumnDefinition Width="*"/>
        <ColumnDefinition Width="Auto"/>
        <ColumnDefinition Width="*"/>
      </Grid.ColumnDefinitions>
      <Border Grid.Column="0" Height="1" Background="{DynamicResource BorderSubtle}" VerticalAlignment="Center" Margin="0,0,8,0"/>
      <TextBlock Grid.Column="1" Text="{Binding Label}" FontSize="10" Foreground="{DynamicResource InkMuted}" TextWrapping="NoWrap"/>
      <Border Grid.Column="2" Height="1" Background="{DynamicResource BorderSubtle}" VerticalAlignment="Center" Margin="8,0,0,0"/>
    </Grid>

    <!-- Compact Group Pill -->
    <Button Tag="group" Visibility="{Binding GroupVisibility}" Margin="0,2" Cursor="Hand" FocusVisualStyle="{x:Null}">
      <Button.Style>
        <Style TargetType="Button">
          <Setter Property="Template">
            <Setter.Value>
              <ControlTemplate TargetType="Button">
                <Border x:Name="CGBd" Background="{DynamicResource BgGroupPill}" BorderBrush="{DynamicResource BorderGroupPill}" BorderThickness="1" CornerRadius="6" Padding="8,4">
                  <TextBlock Text="{Binding Label}" FontSize="10.5" Foreground="{DynamicResource FgGroupPill}" TextWrapping="Wrap"/>
                </Border>
                <ControlTemplate.Triggers>
                  <Trigger Property="IsMouseOver" Value="True">
                    <Setter TargetName="CGBd" Property="Background" Value="{DynamicResource BgGroupPillHover}"/>
                  </Trigger>
                </ControlTemplate.Triggers>
              </ControlTemplate>
            </Setter.Value>
          </Setter>
        </Style>
      </Button.Style>
    </Button>

    <!-- Compact Entry Card -->
    <Border x:Name="CompactCard" Visibility="{Binding EntryVisibility}" CornerRadius="7" Margin="0,1.5" BorderThickness="1">
      <Border.Style>
        <Style TargetType="Border">
          <Setter Property="Background" Value="{DynamicResource BgCard}"/>
          <Setter Property="BorderBrush" Value="{DynamicResource BorderCard}"/>
          <Setter Property="Padding" Value="9,6"/>
          <Style.Triggers>
            <Trigger Property="IsMouseOver" Value="True">
              <Setter Property="Background" Value="{DynamicResource BgCardHover}"/>
              <Setter Property="BorderBrush" Value="{DynamicResource BorderCardHover}"/>
            </Trigger>
            <DataTrigger Binding="{Binding IsSelected, RelativeSource={RelativeSource AncestorType=ListBoxItem}}" Value="True">
              <Setter Property="Background" Value="{DynamicResource BgCardSelected}"/>
              <Setter Property="BorderBrush" Value="{DynamicResource BorderAccent}"/>
            </DataTrigger>
            <DataTrigger Binding="{Binding RelativeSource={RelativeSource AncestorType=ListBox}, Path=Tag}" Value="locked">
              <Setter Property="Background" Value="{DynamicResource BgCardLocked}"/>
              <Setter Property="BorderBrush" Value="Transparent"/>
              <Setter Property="Padding" Value="8,5"/>
            </DataTrigger>
          </Style.Triggers>
        </Style>
      </Border.Style>

      <StackPanel>
        <!-- Compact Header -->
        <Grid>
          <Grid.ColumnDefinitions>
            <ColumnDefinition Width="*"/>
            <ColumnDefinition Width="Auto"/>
          </Grid.ColumnDefinitions>

          <WrapPanel Grid.Column="0" VerticalAlignment="Center">
            <Ellipse Width="5" Height="5" VerticalAlignment="Center" Margin="0,0,6,0">
              <Ellipse.Style>
                <Style TargetType="Ellipse">
                  <Setter Property="Fill" Value="{DynamicResource InkMuted}"/>
                  <Style.Triggers>
                    <DataTrigger Binding="{Binding Source}" Value="剪贴板">
                      <Setter Property="Fill" Value="{DynamicResource AccentMint}"/>
                    </DataTrigger>
                    <DataTrigger Binding="{Binding Source}" Value="识图">
                      <Setter Property="Fill" Value="{DynamicResource AccentLavender}"/>
                    </DataTrigger>
                    <DataTrigger Binding="{Binding StatusKind}" Value="error">
                      <Setter Property="Fill" Value="{DynamicResource AccentRose}"/>
                    </DataTrigger>
                    <DataTrigger Binding="{Binding StatusKind}" Value="interrupted">
                      <Setter Property="Fill" Value="{DynamicResource AccentAmber}"/>
                    </DataTrigger>
                  </Style.Triggers>
                </Style>
              </Ellipse.Style>
            </Ellipse>

            <TextBlock Text="{Binding Time}" FontFamily="Cascadia Mono, Consolas, Segoe UI" FontSize="10.5"
                       Foreground="{DynamicResource InkMuted}" VerticalAlignment="Center" Margin="0,0,6,0"/>

            <!-- Locked-mode static speaker badge -->
            <Border CornerRadius="3.5" Padding="5,1" Margin="0,0,4,0" VerticalAlignment="Center">
              <Border.Style>
                <Style TargetType="Border">
                  <Setter Property="Visibility" Value="Collapsed"/>
                  <Setter Property="Background" Value="{DynamicResource AccentSkyDim}"/>
                  <Style.Triggers>
                    <DataTrigger Binding="{Binding SpeakerKind}" Value="other">
                      <Setter Property="Background" Value="{DynamicResource AccentLavenderDim}"/>
                    </DataTrigger>
                    <DataTrigger Binding="{Binding SpeakerKind}" Value="custom">
                      <Setter Property="Background" Value="{DynamicResource AccentMintDim}"/>
                    </DataTrigger>
                    <MultiDataTrigger>
                      <MultiDataTrigger.Conditions>
                        <Condition Binding="{Binding RelativeSource={RelativeSource AncestorType=ListBox}, Path=Tag}" Value="locked"/>
                        <Condition Binding="{Binding SpeakerBadgeVisibility}" Value="Visible"/>
                      </MultiDataTrigger.Conditions>
                      <Setter Property="Visibility" Value="Visible"/>
                    </MultiDataTrigger>
                  </Style.Triggers>
                </Style>
              </Border.Style>
              <TextBlock Text="{Binding SpeakerBadge}" FontSize="10" FontWeight="SemiBold" TextWrapping="NoWrap">
                <TextBlock.Style>
                  <Style TargetType="TextBlock">
                    <Setter Property="Foreground" Value="{DynamicResource AccentSky}"/>
                    <Style.Triggers>
                      <DataTrigger Binding="{Binding SpeakerKind}" Value="other">
                        <Setter Property="Foreground" Value="{DynamicResource AccentLavender}"/>
                      </DataTrigger>
                      <DataTrigger Binding="{Binding SpeakerKind}" Value="custom">
                        <Setter Property="Foreground" Value="{DynamicResource AccentMint}"/>
                      </DataTrigger>
                    </Style.Triggers>
                  </Style>
                </TextBlock.Style>
              </TextBlock>
            </Border>

            <!-- Interactive-mode clickable speaker pill -->
            <Button Tag="speaker" Cursor="Hand" VerticalAlignment="Center" Margin="0,0,4,0" ToolTip="选择发言方" FocusVisualStyle="{x:Null}">
              <Button.Style>
                <Style TargetType="Button">
                  <Setter Property="Visibility" Value="{Binding TextVisibility}"/>
                  <Setter Property="Template">
                    <Setter.Value>
                      <ControlTemplate TargetType="Button">
                        <Border CornerRadius="3.5" Padding="5,1" Background="{DynamicResource BgBadgeNeutral}">
                          <TextBlock Text="{Binding Speaker}" FontSize="10" FontWeight="SemiBold" TextWrapping="NoWrap">
                            <TextBlock.Style>
                              <Style TargetType="TextBlock">
                                <Setter Property="Foreground" Value="{DynamicResource InkMuted}"/>
                                <Style.Triggers>
                                  <DataTrigger Binding="{Binding SpeakerKind}" Value="me">
                                    <Setter Property="Foreground" Value="{DynamicResource AccentSky}"/>
                                  </DataTrigger>
                                  <DataTrigger Binding="{Binding SpeakerKind}" Value="other">
                                    <Setter Property="Foreground" Value="{DynamicResource AccentLavender}"/>
                                  </DataTrigger>
                                  <DataTrigger Binding="{Binding SpeakerKind}" Value="custom">
                                    <Setter Property="Foreground" Value="{DynamicResource AccentMint}"/>
                                  </DataTrigger>
                                </Style.Triggers>
                              </Style>
                            </TextBlock.Style>
                          </TextBlock>
                        </Border>
                      </ControlTemplate>
                    </Setter.Value>
                  </Setter>
                  <Style.Triggers>
                    <DataTrigger Binding="{Binding RelativeSource={RelativeSource AncestorType=ListBox}, Path=Tag}" Value="locked">
                      <Setter Property="Visibility" Value="Collapsed"/>
                    </DataTrigger>
                  </Style.Triggers>
                </Style>
              </Button.Style>
            </Button>
          </WrapPanel>

          <!-- Compact Hover Actions -->
          <StackPanel Grid.Column="1" Orientation="Horizontal" VerticalAlignment="Center">
            <StackPanel.Style>
              <Style TargetType="StackPanel">
                <Setter Property="Opacity" Value="0"/>
                <Style.Triggers>
                  <DataTrigger Binding="{Binding IsMouseOver, ElementName=CompactCard}" Value="True">
                    <Setter Property="Opacity" Value="1"/>
                  </DataTrigger>
                  <DataTrigger Binding="{Binding IsSelected, RelativeSource={RelativeSource AncestorType=ListBoxItem}}" Value="True">
                    <Setter Property="Opacity" Value="1"/>
                  </DataTrigger>
                  <DataTrigger Binding="{Binding RelativeSource={RelativeSource AncestorType=ListBox}, Path=Tag}" Value="locked">
                    <Setter Property="Visibility" Value="Collapsed"/>
                  </DataTrigger>
                </Style.Triggers>
              </Style>
            </StackPanel.Style>
            <Button Tag="edit_toggle" Content="改" Visibility="{Binding ReadingTextVisibility}" Style="{DynamicResource MicroActionButton}" Padding="5,1" FontSize="10.5"/>
            <Button Tag="copy" Content="复制" Visibility="{Binding TextVisibility}" Style="{DynamicResource MicroActionButton}" Padding="5,1" FontSize="10.5"/>
            <Button Tag="delete" Content="删" Style="{DynamicResource DangerMicroButton}" Padding="5,1" FontSize="10.5"/>
          </StackPanel>
        </Grid>

        <!-- Compact Reading Body -->
        <TextBlock Text="{Binding DisplayText}" Foreground="{DynamicResource InkPrimary}" FontSize="12.8" LineHeight="19"
                   TextWrapping="Wrap" Margin="0,4,0,0">
          <TextBlock.Style>
            <Style TargetType="TextBlock">
              <Setter Property="Visibility" Value="{Binding ReadingTextVisibility}"/>
              <Style.Triggers>
                <MultiDataTrigger>
                  <MultiDataTrigger.Conditions>
                    <Condition Binding="{Binding RelativeSource={RelativeSource AncestorType=ListBox}, Path=Tag}" Value="locked"/>
                    <Condition Binding="{Binding TextVisibility}" Value="Visible"/>
                  </MultiDataTrigger.Conditions>
                  <Setter Property="Visibility" Value="Visible"/>
                </MultiDataTrigger>
              </Style.Triggers>
            </Style>
          </TextBlock.Style>
        </TextBlock>

        <!-- Compact Inline Edit Box -->
        <TextBox Tag="edit" Text="{Binding EditText, Mode=TwoWay, UpdateSourceTrigger=PropertyChanged}"
                 TextWrapping="Wrap" AcceptsReturn="True" MinHeight="32" FontSize="12.5" Padding="6,5" Margin="0,5,0,0">
          <TextBox.Style>
            <Style TargetType="TextBox" BasedOn="{StaticResource {x:Type TextBox}}">
              <Setter Property="Visibility" Value="{Binding EditingBoxVisibility}"/>
              <Style.Triggers>
                <DataTrigger Binding="{Binding RelativeSource={RelativeSource AncestorType=ListBox}, Path=Tag}" Value="locked">
                  <Setter Property="Visibility" Value="Collapsed"/>
                </DataTrigger>
              </Style.Triggers>
            </Style>
          </TextBox.Style>
        </TextBox>

        <!-- Compact Status Line -->
        <TextBlock Text="{Binding Info}" Visibility="{Binding InfoVisibility}" FontSize="11" Margin="0,4,0,0" TextWrapping="Wrap">
          <TextBlock.Style>
            <Style TargetType="TextBlock">
              <Setter Property="Foreground" Value="{DynamicResource AccentAmber}"/>
              <Style.Triggers>
                <DataTrigger Binding="{Binding StatusKind}" Value="pending">
                  <Setter Property="Foreground" Value="{DynamicResource AccentSky}"/>
                </DataTrigger>
                <DataTrigger Binding="{Binding StatusKind}" Value="error">
                  <Setter Property="Foreground" Value="{DynamicResource AccentRose}"/>
                </DataTrigger>
              </Style.Triggers>
            </Style>
          </TextBlock.Style>
        </TextBlock>

        <!-- Compact Recovery Buttons -->
        <WrapPanel Margin="0,5,0,0">
          <WrapPanel.Style>
            <Style TargetType="WrapPanel">
              <Setter Property="Visibility" Value="{Binding RecoveryBarVisibility}"/>
              <Style.Triggers>
                <DataTrigger Binding="{Binding RelativeSource={RelativeSource AncestorType=ListBox}, Path=Tag}" Value="locked">
                  <Setter Property="Visibility" Value="Collapsed"/>
                </DataTrigger>
              </Style.Triggers>
            </Style>
          </WrapPanel.Style>
          <Button Tag="restore" Content="恢复" Visibility="{Binding RestoreVisibility}" Style="{DynamicResource RecoveryPillButton}" Padding="7,2" FontSize="10.5" Margin="0,0,4,0"/>
          <Button Tag="retry" Content="重试" Visibility="{Binding RetryVisibility}" Style="{DynamicResource RecoveryPillButton}" Padding="7,2" FontSize="10.5" Margin="0,0,4,0"/>
          <Button Tag="full" Content="原图重试" Visibility="{Binding FullRetryVisibility}" Style="{DynamicResource SecondaryButton}" Padding="7,2" FontSize="10.5" Margin="0,0,4,0"/>
          <Button Tag="cancel" Content="取消" Visibility="{Binding CancelVisibility}" Style="{DynamicResource DangerMicroButton}" Padding="6,2" FontSize="10.5"/>
        </WrapPanel>
      </StackPanel>
    </Border>

  </Grid>
</DataTemplate>
""";
}
