using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.AI;
using StockNestMVC.AI;
using StockNestMVC.DTOs.Ai;
using StockNestMVC.Interfaces;

namespace StockNestMVC.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class AiController : ControllerBase
{
    private readonly IChatClient _chatClient;
    private readonly IUserGroupService _userGroupService;
    private readonly ICategoryRepository _categoryRepo;

    public AiController(IChatClient chatClient, IUserGroupService userGroupService,
        ICategoryRepository categoryRepo)
    {
        _chatClient = chatClient;
        _userGroupService = userGroupService;
        _categoryRepo = categoryRepo;
    }

    [EnableRateLimiting("ai")]
    [HttpPost("group/{groupId}/propose-item")]
    public async Task<IActionResult> ProposeItem(int groupId, AiProposeRequestDto request)
    {
        await _userGroupService.ValidateMutationOperations(User, groupId);

        // Only "user" and "assistant" are accepted, so the client can never inject instructions.
        if (request.Messages.Any(m => m.Role != "user" && m.Role != "assistant"))
            return BadRequest(new { message = "Invalid message role." });

        var categories = await _categoryRepo.GetCategoriesInGroup(groupId);
        var tools = new InventoryTools(categories);

        var messages = new List<ChatMessage>
        {
            new(ChatRole.System,
                "You help add inventory items. Call ProposeItem only when the user has given " +
                "name, quantity and category. Never guess; ask for what is missing. " +
                "Reply in the user's language, Swedish or English."),
            new(ChatRole.System,
                "Existing categories: " + string.Join(", ", categories.Select(c => c.Name)))
        };

        messages.AddRange(request.Messages.Select(m =>
            new ChatMessage(m.Role == "assistant" ? ChatRole.Assistant : ChatRole.User, m.Text)));

        var options = new ChatOptions { Tools = [AIFunctionFactory.Create(tools.ProposeItem)] };

        try
        {
            var response = await _chatClient.GetResponseAsync(messages, options);
            return Ok(new { reply = response.Text, proposal = tools.Proposal });
        }
        catch (Google.GenAI.ServerError)
        {
            return StatusCode(503, new { message = "The AI is busy right now. Please try again shortly." });
        }
    }
}
