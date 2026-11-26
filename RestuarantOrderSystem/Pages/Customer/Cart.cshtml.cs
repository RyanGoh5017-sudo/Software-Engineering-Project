using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using RestuarantOrderSystem.Data;
using RestuarantOrderSystem.Models;
using RestuarantOrderSystem.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Text.Json;
using System.Threading.Tasks;

namespace RestuarantOrderSystem.Pages.Customer
{
    public class CartModel : PageModel
    {
        private readonly ApplicationDbContext _context;
        private const string CartSessionKey = "Cart"; // Change to match the key used in GetCart()

        public CartModel(ApplicationDbContext context)
        {
            _context = context;
        }

        public List<CartItemDto> CartItems { get; set; } = new();
        public decimal TotalAmount { get; set; }

        [BindProperty]
        public string PaymentMethod { get; set; } = "Credit Card";

        public void OnGet()
        {
            LoadCart();
        }

        public IActionResult OnPostRemove(int menuItemId)
        {
            var cart = HttpContext.Session.GetCart();
            var itemToRemove = cart.FirstOrDefault(c => c.MenuItemId == menuItemId);

            if (itemToRemove != null)
            {
                cart.Remove(itemToRemove);
                HttpContext.Session.SetString(CartSessionKey, JsonSerializer.Serialize(cart));
            }

            LoadCart();
            return RedirectToPage();
        }

        public async Task<IActionResult> OnPostCheckoutAsync()
        {
            CartItems = HttpContext.Session.GetCart();
            if (!CartItems.Any()) return RedirectToPage("/Customer/Menu");

            // Safeguard prices and quantities before checkout processing
            foreach (var item in CartItems)
            {
                item.Price = Math.Max(0, item.Price);
                item.Quantity = Math.Max(1, item.Quantity);
            }

            bool isLoggedIn = false;
            int userId = 0;
            var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!string.IsNullOrEmpty(userIdClaim) && int.TryParse(userIdClaim, out int parsedUserId) && parsedUserId > 0)
            {
                userId = parsedUserId;
                isLoggedIn = true;
            }
            else
            {
                var fallbackUser = await _context.Users
                    .OrderBy(u => u.UserId)
                    .FirstOrDefaultAsync();

                if (fallbackUser == null)
                {
                    ModelState.AddModelError(string.Empty, "No valid user account exists to associate with this order.");
                    TotalAmount = Math.Max(0, CartItems.Sum(c => c.Price * c.Quantity));
                    return Page();
                }

                userId = fallbackUser.UserId;
            }

            var defaultTable = await _context.Tables
                .OrderBy(t => t.TableId)
                .FirstOrDefaultAsync();

            if (defaultTable == null)
            {
                ModelState.AddModelError(string.Empty, "No restaurant table is available to assign to this order.");
                TotalAmount = Math.Max(0, CartItems.Sum(c => c.Price * c.Quantity));
                return Page();
            }

            decimal finalTotal = Math.Max(0, CartItems.Sum(c => c.Price * c.Quantity));

            var order = new Order
            {
                UserId = userId,
                TableId = defaultTable.TableId,
                TotalAmount = finalTotal,
                Status = OrderStatus.Pending,
                OrderDate = DateTime.UtcNow
            };

            foreach (var item in CartItems)
            {
                order.OrderItems.Add(new OrderItem
                {
                    MenuItemId = item.MenuItemId,
                    Quantity = item.Quantity,
                    UnitPrice = item.Price
                });
            }

            var payment = new Payment
            {
                Order = order,
                Amount = order.TotalAmount,
                PaymentMethod = PaymentMethod,
                Status = PaymentStatus.Paid,
                PaymentDate = DateTime.UtcNow
            };

            _context.Orders.Add(order);
            _context.Payments.Add(payment);
            await _context.SaveChangesAsync();

            HttpContext.Session.ClearCart();

            if (isLoggedIn)
            {
                return RedirectToPage("/Customer/Orders");
            }

            return RedirectToPage("/Customer/Menu");
        }

        private void LoadCart()
        {
            CartItems = HttpContext.Session.GetCart();

            // Safeguard against negative prices or quantities in session
            foreach (var item in CartItems)
            {
                item.Price = Math.Max(0, item.Price);
                item.Quantity = Math.Max(1, item.Quantity);
            }

            // Calculate total with negative-value protection
            TotalAmount = Math.Max(0, CartItems.Sum(c => c.Price * c.Quantity));
        }
    }
}