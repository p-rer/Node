using System.Windows.Media;
using Node.Graph;

namespace Node.Nodes.Shader;

public sealed class ShaderCategory : INodeCategory
{
    public string Category => "NodeEffectKey_GeneratorCategoryName/NodeEffectKey_ShaderCategoryName";
    public string Color => nameof(Colors.MediumPurple);
}
