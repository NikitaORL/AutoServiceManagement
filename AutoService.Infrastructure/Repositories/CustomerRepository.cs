
using AutoService.Core.Entities;
using AutoService.Core.Interfaces;
using AutoService.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace AutoService.Infrastructure.Repositories
{
    public class CustomerRepository : ICustomerRepository
    {
        private readonly AppDbContext _context;

        public CustomerRepository(AppDbContext context)
        {
            _context = context;
        }

        public async Task<List<Customer>> GetAllAsync()
        {
            return await _context.Customers.ToListAsync();
        }

        public async Task<Customer?> GetByIdAsync(int id)
        {
            return await _context.Customers.FindAsync(id);
        }

        public async Task AddAsync(Customer customer)
        {
            await _context.Customers.AddAsync(customer);
            await _context.SaveChangesAsync();
        }

        public async Task UpdateAsync(Customer customer)
        {
            _context.Customers.Update(customer);
            await _context.SaveChangesAsync();
        }

        public async Task DeleteAsync(int id)
        {
            var customer = await _context.Customers.FindAsync(id);

            if (customer == null)
                return;

            bool hasRelatedRecords =
                await _context.Cars.AnyAsync(c => c.CustomerId == id) ||
                await _context.Appointments.AnyAsync(a => a.CustomerId == id) ||
                await _context.Users.AnyAsync(u => u.CustomerId == id) ||
                await _context.Notifications.AnyAsync(n => n.CustomerId == id);

            if (hasRelatedRecords)
                throw new InvalidOperationException(
                    "Klienti ei saa kustutada, sest tal on seotud konto, sõidukid või broneeringud.");

            _context.Customers.Remove(customer);
            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                throw new InvalidOperationException(
                    "Klienti ei saa kustutada, sest temaga on seotud andmed.");
            }
        }

        public async Task<bool> HasCarsAsync(int customerId)
        {
            return await _context.Cars
                .AnyAsync(c => c.CustomerId == customerId);
        }

    }
}
