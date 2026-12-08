using Microsoft.AspNetCore.Identity;
using StockNestMVC.DTOs;
using StockNestMVC.DTOs.Item;
using StockNestMVC.Exceptions;
using StockNestMVC.Interfaces;
using StockNestMVC.Mappers;
using StockNestMVC.Models;
using System.Security.Claims;

namespace StockNestMVC.Services;

public class ItemService : IItemService
{
    private readonly UserManager<AppUser> _userManager;
    private readonly IItemRepository _itemRepo;
    private readonly ICategoryRepository _categoryRepo;
    private readonly IUserGroupService _userGroupService;
    private readonly INotificationRepository _notificationService;

    public ItemService(UserManager<AppUser> userManager, IItemRepository itemRepo, ICategoryRepository categoryRepo, IUserGroupService userGroupService, INotificationRepository notificationService)
    {
        _userManager = userManager;
        _itemRepo = itemRepo;
        _categoryRepo = categoryRepo;
        _userGroupService = userGroupService;
        _notificationService = notificationService;
    }

    public async Task<ItemDto> CreateItem(int groupId, int categoryId, ClaimsPrincipal claimsPrincipal, CreateItemDto createItemDto)
    {
        var (user, membership) = await _userGroupService.ValidateMutationOperations(claimsPrincipal, groupId);

        var category = await _categoryRepo.GetCategoryById(groupId, categoryId);

        if (category == null)
            throw new NotFoundException("Category not found");

        var duplicateItem = await _itemRepo.GetDuplicateItem(categoryId, createItemDto.Name, null);

        if (duplicateItem != null) 
        { 
            throw new ConflictException(
                "An item with the same name already exists in the category",
                new
                {
                    existingItem = duplicateItem.ToItemDto(duplicateItem.CreatedBy, duplicateItem.UpdatedBy)
                }                
            ); 
        
        }

        var item = new Item
        {
            Name = createItemDto.Name,
            Quantity = createItemDto.Quantity,
            CategoryId = categoryId,
            CreatedBy = user.Id
        };

        string message = $"{user.FullName} created a new item in category {category.Name}";

        await _itemRepo.CreateItem(item);

        await _notificationService.NotifyGroupMembers(groupId, user.Id, message, Enums.NotificationType.ItemCreated, categoryId, item.ItemId);

        return item.ToItemDto(user.FullName, null);
    }

    public async Task<PaginatedResultDto<ItemDto>> GetAll(int groupId, int categoryId, ClaimsPrincipal claimsPrincipal, int page, int size)
    {
        var (user, membership) = await _userGroupService.ValidateMembership(claimsPrincipal, groupId);

        var category = await _categoryRepo.GetCategoryById(groupId, categoryId);

        if (category == null) 
            throw new NotFoundException("Category not found");

        var (items, total) = await _itemRepo.GetAll(groupId, categoryId, page, size);

        var itemsDto = new List<ItemDto>();

        foreach(var item in items)
        {
            var (creator, updator) = await GetCreatorUpdatorNames(item, user);
            itemsDto.Add(item.ToItemDto(creator, updator));
        }

        bool hasNextPage = (page * size) < total;

        int totalPages = (int)Math.Ceiling((double)total / size); ;

        return new PaginatedResultDto<ItemDto>
        {
            Items = itemsDto,
            TotalCount = total,
            PageNumber = page,
            PageSize = size,
            HasNextPage = hasNextPage,
            MyRole = membership.Role,
            TotalPagesCount = totalPages
        };
    }

    public async Task<ItemDto?> GetItemById(int groupId, int categoryId, int itemId, ClaimsPrincipal claimsPrincipal)
    {
        var (user, membership) = await _userGroupService.ValidateMembership(claimsPrincipal, groupId);

        var category = await _categoryRepo.GetCategoryById(groupId, categoryId);

        if (category == null) 
            throw new NotFoundException("Category not found");

        var item = await _itemRepo.GetItemById(categoryId, itemId);

        if (item == null) 
            throw new NotFoundException("Item was not found");

        var (creator, updator) = await GetCreatorUpdatorNames(item, user);

        return item.ToItemDto(creator, updator);
    }

    public async Task<ItemDto?> UpdateItem(int groupId, int categoryId, int itemId, ClaimsPrincipal claimsPrincipal, CreateItemDto updateItemDto)
    {
        var (user, membership) = await _userGroupService.ValidateMutationOperations(claimsPrincipal, groupId);

        var category = await _categoryRepo.GetCategoryById(groupId, categoryId);

        if (category == null) 
            throw new NotFoundException("Category not found");

        var item = await _itemRepo.GetItemById(categoryId, itemId);

        if (item == null) 
            throw new NotFoundException("Item was not found");

        var duplicate = await _itemRepo.CheckDuplicateItem(categoryId, updateItemDto.Name, itemId);

        if (duplicate) 
            throw new ConflictException("Item with the same name already exists in this category");

        item.Name = updateItemDto.Name;
        item.Quantity = updateItemDto.Quantity;
        item.UpdatedAt = DateTime.UtcNow;
        item.UpdatedBy = user.Id;

        await _itemRepo.UpdateItem(item);


        string message = $"{user.FullName} updated item {item.Name} in category {category.Name}";
        await _notificationService.NotifyGroupMembers(groupId, user.Id, message, Enums.NotificationType.ItemUpdated, categoryId, itemId);

        return item.ToItemDto(user.FullName, item.UpdatedBy);
    }

    public async Task<IEnumerable<ItemDto?>> DeleteItem(int groupId, int categoryId, List<int> itemIds, ClaimsPrincipal claimsPrincipal)
    {
        var (user, membership) = await _userGroupService.ValidateMutationOperations(claimsPrincipal, groupId);

        var category = await _categoryRepo.GetCategoryById(groupId, categoryId);

        if (category == null) 
            throw new NotFoundException("Category not found");

        var items = await _itemRepo.DeleteItem(category.CategoryId, itemIds);

        var itemNames = string.Join(",", items.Select(i => i.Name));

        string message = $"{user.FullName} deleted item(s) {itemNames} from category {category.Name}";
        await _notificationService.NotifyGroupMembers(groupId, user.Id, message, Enums.NotificationType.ItemUpdated, categoryId);

        return items.Select(i => i.ToItemDto(i.CreatedBy, i.UpdatedBy));
    }

    private async Task<(string? createdBy, string? updatedBy)> GetCreatorUpdatorNames(Item item, AppUser currentUser)
    {
        string? creatorName = null;
        if (item.CreatedBy != null)
        {
            var creator = await _userManager.FindByIdAsync(item.CreatedBy);
            creatorName = item.CreatedBy == currentUser.Id ? "You" : creator?.FullName;
        }

        string? updaterName = null;
        if (item.UpdatedBy != null)
        {
            var updator = await _userManager.FindByIdAsync(item.UpdatedBy);
            updaterName = item.UpdatedBy == currentUser.Id ? "You" : updator?.FullName;
        }
        return (creatorName, updaterName);
    }

    public async Task<int> GetPageIndex(ClaimsPrincipal claimsPrincipal, int groupId, int categoryId, int itemId)
    {
        var (user, membership) = await _userGroupService.ValidateMutationOperations(claimsPrincipal, groupId);

        var category = await _categoryRepo.GetCategoryById(groupId, categoryId);

        if (category == null) 
            throw new NotFoundException("Category not found");

        var pageIndex = await _itemRepo.GetItemPageIndex(user, categoryId, itemId);

        return pageIndex;
    }
}
