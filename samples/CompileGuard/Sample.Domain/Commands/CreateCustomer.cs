using Cirreum.Authorization;
using Cirreum.Authorization.Operations;
using FluentValidation;

namespace Sample.Domain.Customers;

public sealed record CreateCustomer(string Name, string TenantId) : IAuthorizableOperation<string>;

public sealed class CreateCustomerValidator : AbstractValidator<CreateCustomer> {
    public CreateCustomerValidator() {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.TenantId).NotEmpty();
    }
}

public sealed class CreateCustomerAuthorizer : AuthorizerBase<CreateCustomer> {
    public CreateCustomerAuthorizer() {
        this.HasAnyRole(ApplicationRoles.AppAdminRole, ApplicationRoles.AppManagerRole);
    }
}
