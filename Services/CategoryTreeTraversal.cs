using InMemoryCacheAndSearchService.DataStructures;
using InMemoryCacheAndSearchService.Models;

namespace InMemoryCacheAndSearchService.Services;

/// <summary>Depth-first and breadth-first traversals for category trees and graphs.</summary>
public static class CategoryTreeTraversal
{
    /// <summary>Pre-order recursive DFS; uses O(h) call-stack space.</summary>
    public static List<string> DfsRecursive(CategoryNode root)
    {
        ArgumentNullException.ThrowIfNull(root);
        var result = new List<string>();
        Visit(root, result);
        return result;
    }

    /// <summary>Pre-order iterative DFS; reverse child pushes preserve left-to-right order.</summary>
    public static List<string> DfsIterative(CategoryNode root)
    {
        ArgumentNullException.ThrowIfNull(root);
        var result = new List<string>();
        var pending = new Stack<CategoryNode>();
        pending.Push(root);

        while (pending.TryPop(out var current))
        {
            result.Add(current.Name);
            for (var index = current.Children.Count - 1; index >= 0; index--)
            {
                pending.Push(current.Children[index]);
            }
        }

        return result;
    }

    /// <summary>Breadth-first tree traversal visits nodes level by level (O(w) queue space).</summary>
    public static List<string> BfsTree(CategoryNode root)
    {
        ArgumentNullException.ThrowIfNull(root);
        var result = new List<string>();
        var pending = new Queue<CategoryNode>();
        pending.Enqueue(root);

        while (pending.TryDequeue(out var current))
        {
            result.Add(current.Name);
            foreach (var child in current.Children)
            {
                pending.Enqueue(child);
            }
        }

        return result;
    }

    /// <summary>Breadth-first graph traversal; visited-on-enqueue prevents cycles and duplicates.</summary>
    public static List<string> BfsGraph(CategoryGraph graph, string start)
    {
        ValidateStart(graph, start);
        var result = new List<string>();
        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { start.Trim() };
        var pending = new Queue<string>();
        pending.Enqueue(start.Trim());

        while (pending.TryDequeue(out var current))
        {
            result.Add(current);
            foreach (var neighbor in graph.EnumerateNeighbors(current))
            {
                if (visited.Add(neighbor))
                {
                    pending.Enqueue(neighbor);
                }
            }
        }

        return result;
    }

    /// <summary>Depth-first graph traversal; visited-on-push prevents cycles and duplicates.</summary>
    public static List<string> DfsGraph(CategoryGraph graph, string start)
    {
        ValidateStart(graph, start);
        var result = new List<string>();
        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { start.Trim() };
        var pending = new Stack<string>();
        pending.Push(start.Trim());

        while (pending.TryPop(out var current))
        {
            result.Add(current);
            foreach (var neighbor in graph.EnumerateNeighbors(current))
            {
                if (visited.Add(neighbor))
                {
                    pending.Push(neighbor);
                }
            }
        }

        return result;
    }

    private static void Visit(CategoryNode node, List<string> result)
    {
        result.Add(node.Name);
        foreach (var child in node.Children)
        {
            Visit(child, result);
        }
    }

    private static void ValidateStart(CategoryGraph graph, string start)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(start);
        if (!graph.ContainsVertex(start))
        {
            throw new KeyNotFoundException($"Category '{start}' is not present in the graph.");
        }
    }
}