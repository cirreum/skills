using Cirreum;
using Cirreum.Conductor;
using Cirreum.Exceptions;
using Cirreum.Persistence;
using Sample.Domain.Customers;

namespace Sample.Infrastructure.Customers;

public sealed class GetCustomerHandler(IRepository<CustomerEntity> repository)
    : IOperationHandler<GetCustomer, Customer> {

    public async Task<Result<Customer>> HandleAsync(
        GetCustomer operation, CancellationToken cancellationToken) {

        var entity = await repository.FirstOrNullAsync(
            c => c.Id == operation.Id, includeDeleted: false, cancellationToken);

        return entity is not null
            ? entity.ToCustomer()
            : Result<Customer>.Fail(new NotFoundException(operation.Id));
    }
}
