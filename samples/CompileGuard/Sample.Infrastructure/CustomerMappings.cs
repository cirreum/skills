using Sample.Domain.Customers;

namespace Sample.Infrastructure.Customers;

public static class CustomerMappings {
    public static Customer ToCustomer(this CustomerEntity e) =>
        new(e.Id, e.Name, e.TenantId);
}
