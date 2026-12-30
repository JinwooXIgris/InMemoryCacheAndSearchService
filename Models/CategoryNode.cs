namespace InMemoryCacheAndSearchService.Models;

/// <summary>A top-down category tree node; children are changed only through AddChild.</summary>
public sealed class CategoryNode
{
    private readonly List<CategoryNode> _children = new();

    public string Name { get; }
    public string? Description { get; set; }
    public IReadOnlyList<CategoryNode> Children => _children;
    public bool IsLeaf => _children.Count == 0;

    public CategoryNode(string name, string? description = null)
    {
        ArgumentNullException.ThrowIfNull(name);
        Name = name.Trim();
        if (Name.Length == 0)
        {
            throw new ArgumentException("Category name cannot be empty or whitespace.", nameof(name));
        }

        Description = description;
    }

    /// <summary>
    /// Adds a child while protecting tree invariants. The reachability check prevents
    /// attaching an ancestor under its descendant, which would introduce a cycle.
    /// </summary>
    public void AddChild(CategoryNode child)
    {
        ArgumentNullException.ThrowIfNull(child);

        if (ReferenceEquals(this, child))
        {
            throw new InvalidOperationException("A category cannot be its own child.");
        }

        if (_children.Any(existing => string.Equals(existing.Name, child.Name, StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException($"A child named '{child.Name}' already exists under '{Name}'.");
        }

        if (ContainsNode(child, this))
        {
            throw new InvalidOperationException("Adding this child would create a category cycle.");
        }

        _children.Add(child);
    }

    private static bool ContainsNode(CategoryNode root, CategoryNode target)
    {
        var pending = new Stack<CategoryNode>();
        var visited = new HashSet<CategoryNode>(ReferenceEqualityComparer.Instance);
        pending.Push(root);

        while (pending.TryPop(out var current))
        {
            if (!visited.Add(current))
            {
                continue;
            }

            if (ReferenceEquals(current, target))
            {
                return true;
            }

            foreach (var descendant in current._children)
            {
                pending.Push(descendant);
            }
        }

        return false;
    }
}
