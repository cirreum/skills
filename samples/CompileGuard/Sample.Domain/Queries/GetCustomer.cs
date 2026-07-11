using Cirreum.Authorization;
using Cirreum.Authorization.Operations;
using FluentValidation;

namespace Sample.Domain.Customers;

public sealed record GetCustomer(string Id) : IAuthorizableOperation<Customer>;

public sealed class GetCustomerValidator : AbstractValidator<GetCustomer> {
    public GetCustomerValidator() {
        RuleFor(x => x.Id).NotEmpty();
    }
}

public sealed class GetCustomerAuthorizer : AuthorizerBase<GetCustomer> {
    public GetCustomerAuthorizer() {
        this.HasRole(ApplicationRoles.AppUserRole);
    }
}
