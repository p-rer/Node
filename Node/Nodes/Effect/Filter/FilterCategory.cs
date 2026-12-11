using System.Windows.Media;
using Node.Graph;

namespace Node.Nodes.Effect.Filter;

public sealed class FilterCategory : INodeCategory
{
    public string Category => "NodeEffectKey_EffectCategoryName/NodeEffectKey_FilterCategoryName";
    public string Color => nameof(Colors.SteelBlue);
}
