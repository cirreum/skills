using Cirreum;
using Cirreum.Conductor;
using Cirreum.Persistence;
using Sample.Domain.Customers;

namespace Sample.Infrastructure.Customers;

public sealed class CreateCustomerHandler(IRepository<CustomerEntity> repository)
    : IOperationHandler<CreateCustomer, string> {

    public async Task<Result<string>> HandleAsync(
        CreateCustomer operation, CancellationToken cancellationToken) {

        var entity = new CustomerEntity {
            Name = operation.Name,
            TenantId = operation.TenantId,
        };

        var created = await repository.CreateAsync(entity, cancellationToken);
        return created.Id;
    }
}
