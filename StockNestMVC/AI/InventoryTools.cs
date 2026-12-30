using StockNestMVC.Models;
using System.ComponentModel;
using System.Text.RegularExpressions;

namespace StockNestMVC.AI;

public record ItemProposal(string Name, int Quantity, int CategoryId, string CategoryName);

public class InventoryTools(IEnumerable<Category> categories)
{
    public ItemProposal? Proposal { get; private set; }

    [Description("Proposes a new item for the user to review. Saves nothing.")]
    public string ProposeItem(string name, int quantity, string category)
    {
        if (name.Length < 2 || name.Length > 100) return "Name must be 2-100 characters.";
        if (quantity < 0 || quantity > 9999) return "Quantity must be 0-9999.";

        static string Clean(string s) => Regex.Replace(s.Trim(), @"\s+", " ");

        var match = categories.FirstOrDefault(c =>
            Clean(c.Name).Equals(Clean(category), StringComparison.OrdinalIgnoreCase));

        if (match == null) return "No such category. Ask the user to choose an existing one.";

        Proposal = new ItemProposal(name, quantity, match.CategoryId, match.Name);
        return "Proposal ready for review.";
    }
}