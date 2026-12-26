using System.Windows;

namespace Foldy.UI.Templates;

/// <summary>폴더 설명 편집기 (위 제목·태그, 왼쪽 입력·오른쪽 미리보기). <see cref="TemplateDialogs.ShowDescriptionEditor"/>로 연다.</summary>
public partial class DescriptionEditorWindow : Window
{
    public DescriptionEditorWindow()
    {
        InitializeComponent();
        Loaded += (_, _) => TitleBox.Focus(); // 바로 제목부터 적게
    }
}
