using Cirreum.Authorization;
using Cirreum.Authorization.Operations;
using FluentValidation;

namespace Sample.Domain.Customers;

public sealed record UpdateCustomerName(string Id, string Name, string? Etag = null) : IAuthorizableOperation;

public sealed class UpdateCustomerNameValidator : AbstractValidator<UpdateCustomerName> {
    public UpdateCustomerNameValidator() {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
    }
}

public sealed class UpdateCustomerNameAuthorizer : AuthorizerBase<UpdateCustomerName> {
    public UpdateCustomerNameAuthorizer() {
        this.HasAnyRole(ApplicationRoles.AppAdminRole, ApplicationRoles.AppManagerRole);
    }
}
