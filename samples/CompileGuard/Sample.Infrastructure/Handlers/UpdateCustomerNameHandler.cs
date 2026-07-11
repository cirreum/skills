using Cirreum;
using Cirreum.Conductor;
using Cirreum.Persistence;
using Sample.Domain.Customers;

namespace Sample.Infrastructure.Customers;

public sealed class UpdateCustomerNameHandler(IRepository<CustomerEntity> repository)
    : IOperationHandler<UpdateCustomerName> {

    public async Task<Result> HandleAsync(
        UpdateCustomerName operation, CancellationToken cancellationToken) {

        await repository.UpdatePartialAsync(
            operation.Id,
            patch => patch.Set(c => c.Name, operation.Name),
            operation.Etag,
            cancellationToken);

        return Result.Success;
    }
}
