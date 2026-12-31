using System.Windows.Media;
using Node.Graph;

namespace Node.Nodes.Shader;

public sealed class ShaderCategory : INodeCategory
{
    public string Category => "NodeEffectKey_GeneratorCategoryName/シェーダー";
    public string Color => nameof(Colors.MediumPurple);
}
