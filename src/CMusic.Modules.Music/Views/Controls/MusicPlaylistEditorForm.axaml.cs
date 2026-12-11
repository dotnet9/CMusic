using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace CMusic.Modules.Music.Views.Controls;

/// <summary>
/// 歌单编辑表单(原型 .playlist-editor):标题 / 提示 / 名称输入(+ 错误行)/ 取消 + 保存。
/// 状态(名字、错误、开合)归宿主页面 VM;这里只承载版式与 Esc 收起。
/// </summary>
public partial class MusicPlaylistEditorForm : UserControl
{
    public static readonly StyledProperty<string> TitleProperty =
        AvaloniaProperty.Register<MusicPlaylistEditorForm, string>(nameof(Title), string.Empty);

    public static readonly StyledProperty<string> HintProperty =
        AvaloniaProperty.Register<MusicPlaylistEditorForm, string>(nameof(Hint), string.Empty);

    public static readonly StyledProperty<string> NameProperty =
        AvaloniaProperty.Register<MusicPlaylistEditorForm, string>(nameof(Name), string.Empty,
            defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<string> ErrorProperty =
        AvaloniaProperty.Register<MusicPlaylistEditorForm, string>(nameof(Error), string.Empty);

    public static readonly StyledProperty<string> PlaceholderProperty =
        AvaloniaProperty.Register<MusicPlaylistEditorForm, string>(nameof(Placeholder), string.Empty);

    public static readonly StyledProperty<string> SaveTextProperty =
        AvaloniaProperty.Register<MusicPlaylistEditorForm, string>(nameof(SaveText), string.Empty);

    public static readonly StyledProperty<string> CancelTextProperty =
        AvaloniaProperty.Register<MusicPlaylistEditorForm, string>(nameof(CancelText), string.Empty);

    public static readonly StyledProperty<bool> NarrowProperty =
        AvaloniaProperty.Register<MusicPlaylistEditorForm, bool>(nameof(Narrow));

    public static readonly StyledProperty<ICommand?> ConfirmCommandProperty =
        AvaloniaProperty.Register<MusicPlaylistEditorForm, ICommand?>(nameof(ConfirmCommand));

    public static readonly StyledProperty<ICommand?> CancelCommandProperty =
        AvaloniaProperty.Register<MusicPlaylistEditorForm, ICommand?>(nameof(CancelCommand));

    static MusicPlaylistEditorForm()
    {
        NarrowProperty.Changed.AddClassHandler<MusicPlaylistEditorForm>((form, _) => form.ApplyNarrow());
    }

    public MusicPlaylistEditorForm()
    {
        InitializeComponent();
    }

    /// <summary>窄档版面(原型 ≤700 .playlist-editor 单列):三段竖排、动作键右对齐;宽档三列。</summary>
    private void ApplyNarrow()
    {
        var narrow = Narrow;
        EditorGrid.ColumnDefinitions = new global::Avalonia.Controls.ColumnDefinitions(narrow ? "*" : ".8*,1.2*,Auto");
        EditorGrid.RowDefinitions = new global::Avalonia.Controls.RowDefinitions(narrow ? "Auto,Auto,Auto" : "Auto");
        EditorGrid.ColumnSpacing = narrow ? 0 : 10;
        EditorGrid.RowSpacing = narrow ? 8 : 0;

        Grid.SetRow(EdCopy, 0);
        Grid.SetColumn(EdCopy, 0);
        EdCopy.Margin = narrow ? default : new global::Avalonia.Thickness(0, 0, 6, 0);
        Grid.SetRow(EdInput, narrow ? 1 : 0);
        Grid.SetColumn(EdInput, narrow ? 0 : 1);
        Grid.SetRow(EdActions, narrow ? 2 : 0);
        Grid.SetColumn(EdActions, narrow ? 0 : 2);
        EdActions.HorizontalAlignment = narrow ? global::Avalonia.Layout.HorizontalAlignment.Right : global::Avalonia.Layout.HorizontalAlignment.Stretch;
    }

    /// <summary>表单标题(「新建歌单」/「重命名歌单」随模式)。</summary>
    public string Title
    {
        get => GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    /// <summary>标题下的小字提示(随模式)。</summary>
    public string Hint
    {
        get => GetValue(HintProperty);
        set => SetValue(HintProperty, value);
    }

    /// <summary>名称输入(TwoWay:VM 与输入框互写)。</summary>
    public string Name
    {
        get => GetValue(NameProperty);
        set => SetValue(NameProperty, value);
    }

    /// <summary>校验错误行(空则不占位)。</summary>
    public string Error
    {
        get => GetValue(ErrorProperty);
        set => SetValue(ErrorProperty, value);
    }

    /// <summary>名称输入占位(新建模式给「输入歌单名称…」,重命名模式留空)。</summary>
    public string Placeholder
    {
        get => GetValue(PlaceholderProperty);
        set => SetValue(PlaceholderProperty, value);
    }

    /// <summary>保存键文案(「创建歌单」/「保存名称」随模式)。</summary>
    public string SaveText
    {
        get => GetValue(SaveTextProperty);
        set => SetValue(SaveTextProperty, value);
    }

    /// <summary>取消键文案。</summary>
    public string CancelText
    {
        get => GetValue(CancelTextProperty);
        set => SetValue(CancelTextProperty, value);
    }

    /// <summary>窄档堆叠(原型 ≤700 .playlist-editor 单列;宿主页档位接进来)。</summary>
    public bool Narrow
    {
        get => GetValue(NarrowProperty);
        set => SetValue(NarrowProperty, value);
    }

    /// <summary>保存(宿主 VM 校验 + 落库)。</summary>
    public ICommand? ConfirmCommand
    {
        get => GetValue(ConfirmCommandProperty);
        set => SetValue(ConfirmCommandProperty, value);
    }

    /// <summary>取消收起。</summary>
    public ICommand? CancelCommand
    {
        get => GetValue(CancelCommandProperty);
        set => SetValue(CancelCommandProperty, value);
    }

    /// <summary>输入框里按 Esc 收起表单(原型 #playlistNameInput 的 Escape 分支)。</summary>
    private void OnNameKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            CancelCommand?.Execute(null);
            e.Handled = true;
        }
    }
}
