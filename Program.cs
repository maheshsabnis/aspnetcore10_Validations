using System.ComponentModel.DataAnnotations; // Imports built-in validation attributes and validation result types.
using Microsoft.AspNetCore.Mvc; // Imports MVC binding attributes such as FromHeader.

var builder = WebApplication.CreateBuilder(args); // Creates the ASP.NET Core application builder from command-line arguments.

builder.Services.AddOpenApi(); // Registers OpenAPI document generation services.
builder.Services.AddEndpointsApiExplorer(); // Registers Minimal API endpoint metadata for Swagger generation.
builder.Services.AddSwaggerGen(); // Registers Swagger document generation services from Swashbuckle.
builder.Services.AddProblemDetails(options => // Registers RFC 7807 ProblemDetails services and starts customization.
{
    options.CustomizeProblemDetails = context => // Configures a callback that runs whenever ProblemDetails is produced.
    {
        context.ProblemDetails.Extensions["traceId"] = context.HttpContext.TraceIdentifier; // Adds the current request trace identifier to error responses.
        context.ProblemDetails.Extensions["api"] = "AspNetCore10ValidationApi"; // Adds this API name to error responses.
    }; // Ends the ProblemDetails customization callback.
}); // Ends ProblemDetails service registration.
builder.Services.AddValidation(); // Enables ASP.NET Core 10 Minimal API validation services.

var app = builder.Build(); // Builds the configured web application.

if (app.Environment.IsDevelopment()) // Checks whether the app is running in the Development environment.
{
    app.MapOpenApi(); // Exposes the generated OpenAPI document in Development.
} // Ends the Development-only OpenAPI configuration block.

app.UseSwagger(); // Exposes the Swagger JSON endpoint at /swagger/v1/swagger.json.
app.UseSwaggerUI(); // Exposes the interactive Swagger UI at /swagger.

app.UseHttpsRedirection(); // Redirects HTTP requests to HTTPS when HTTPS endpoints are configured.

app.MapGet("/", () => new // Maps the root endpoint and returns sample API metadata.
{
    Name = "ASP.NET Core 10 validation sample API", // Provides a display name for the API.
    Features = new[] // Starts the list of validation features demonstrated by this project.
    {
        "ASP.NET Core 10 AddValidation() registration", // Documents AddValidation service registration.
        "Automatic Minimal API validation for request bodies, query values, route values, and headers", // Documents automatic endpoint validation coverage.
        "Nested object and collection validation", // Documents nested model validation support.
        "IValidatableObject model-level validation", // Documents model-level validation support.
        "Custom ValidationAttribute validation", // Documents custom validation attribute support.
        "DisableValidation() endpoint opt-out", // Documents endpoint-level validation opt-out support.
        "ProblemDetails customization for validation failures", // Documents customized validation error responses.
        "Swagger JSON endpoint and Swagger UI" // Documents interactive Swagger API exploration support.
    } // Ends the validation feature list.
}); // Ends the root endpoint mapping.

app.MapPost("/orders", (OrderRequest order) => // Maps an order creation endpoint that validates the request body.
{
    var response = new OrderResponse( // Creates the successful response object after validation succeeds.
        Id: Guid.NewGuid(), // Generates a new order identifier.
        CustomerName: order.CustomerName, // Copies the validated customer name into the response.
        ItemCount: order.Lines.Sum(line => line.Quantity), // Calculates the total quantity across validated order lines.
        Total: order.TotalBeforeDiscount() * (1 - order.DiscountPercent / 100m)); // Calculates the discounted order total.

    return TypedResults.Created($"/orders/{response.Id}", response); // Returns HTTP 201 Created with the new order location.
}) // Ends the order creation endpoint delegate.
.WithName("CreateOrder") // Assigns an endpoint name for link generation and OpenAPI metadata.
.WithSummary("Creates an order after ASP.NET Core 10 Minimal API validation succeeds."); // Adds an OpenAPI summary for the endpoint.

app.MapGet("/products/search", ( // Maps a product search endpoint that validates query and header values.
    [Required, StringLength(40, MinimumLength = 2)] string term, // Requires a query term between 2 and 40 characters.
    [Range(1, 100)] int take = 10, // Restricts the requested result count to the range 1 through 100.
    [FromHeader(Name = "X-Client-Version"), RegularExpression(@"^\d+\.\d+$")] string? clientVersion = null) => // Optionally validates the X-Client-Version header as major.minor.
{
    var products = Enumerable.Range(1, take) // Generates the requested number of sample product rows.
        .Select(index => new ProductSearchResult(index, $"{term}-{index}", clientVersion ?? "not supplied")); // Projects each row into a response model.

    return TypedResults.Ok(products); // Returns HTTP 200 OK with the generated product results.
}) // Ends the product search endpoint delegate.
.WithName("SearchProducts") // Assigns an endpoint name for link generation and OpenAPI metadata.
.WithSummary("Validates query-string and header values before running the endpoint."); // Adds an OpenAPI summary for query and header validation.

app.MapGet("/products/{productId:int}", ([EvenNumber] int productId) => // Maps a product endpoint that validates the route value with a custom attribute.
{
    return TypedResults.Ok(new // Returns a successful response when the custom route validation succeeds.
    {
        ProductId = productId, // Echoes the validated product identifier.
        Message = "The custom EvenNumberAttribute accepted this route value." // Explains why the request passed validation.
    }); // Ends the anonymous response object and OK result.
}) // Ends the product route endpoint delegate.
.WithName("GetProduct") // Assigns an endpoint name for link generation and OpenAPI metadata.
.WithSummary("Validates a route value with a custom validation attribute."); // Adds an OpenAPI summary for route validation.

app.MapPost("/orders/draft", (OrderRequest order) => // Maps a draft endpoint that intentionally bypasses validation.
{
    return TypedResults.Accepted($"/orders/draft/{Guid.NewGuid()}", new // Returns HTTP 202 Accepted even when the body would fail validation.
    {
        Message = "Validation was intentionally disabled for this draft endpoint.", // Explains that validation is disabled for this endpoint.
        order.CustomerName, // Echoes the supplied customer name without validation enforcement.
        Lines = order.Lines.Count // Echoes the supplied number of order lines without validation enforcement.
    }); // Ends the anonymous response object and Accepted result.
}) // Ends the draft order endpoint delegate.
.DisableValidation() // Disables ASP.NET Core 10 validation for this endpoint only.
.WithName("CreateDraftOrder") // Assigns an endpoint name for link generation and OpenAPI metadata.
.WithSummary("Demonstrates the ASP.NET Core 10 DisableValidation() endpoint opt-out."); // Adds an OpenAPI summary for validation opt-out.

app.Run(); // Starts the web application and begins processing requests.

public sealed record OrderRequest( // Defines the validated request body for creating orders.
    [property: Required, StringLength(80, MinimumLength = 3)] string CustomerName, // Requires a customer name between 3 and 80 characters.
    [property: Required, EmailAddress] string Email, // Requires a valid email address.
    [property: Required, MinLength(1)] List<OrderLine> Lines, // Requires at least one nested order line.
    [property: Required] Address ShippingAddress, // Requires a nested shipping address object.
    [property: Range(0, 50)] decimal DiscountPercent) : IValidatableObject // Restricts the discount and enables model-level validation.
{
    public decimal TotalBeforeDiscount() => Lines.Sum(line => line.UnitPrice * line.Quantity); // Calculates the pre-discount total from nested order lines.

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext) // Runs model-level validation after property validation succeeds.
    {
        if (DiscountPercent > 0 && TotalBeforeDiscount() < 50) // Blocks discounts on orders below the minimum eligible total.
        {
            yield return new ValidationResult( // Returns a validation error for the invalid discount rule.
                "Discounts require an order total of at least 50.00 before discount.", // Provides the validation error message.
                [nameof(DiscountPercent), nameof(Lines)]); // Associates the validation error with the related members.
        } // Ends the discount validation rule block.
    } // Ends model-level validation.
} // Ends the OrderRequest model.

public sealed record OrderLine( // Defines a nested order line model validated inside OrderRequest.
    [property: Required, StringLength(60, MinimumLength = 2)] string Sku, // Requires a SKU between 2 and 60 characters.
    [property: Range(1, 25)] int Quantity, // Requires an order quantity between 1 and 25.
    [property: Range(typeof(decimal), "0.01", "9999.99")] decimal UnitPrice); // Requires a positive unit price within the allowed range.
// The Validations Address
public sealed record Address( // Defines a nested shipping address model validated inside OrderRequest.
    [property: Required, StringLength(100)] string Street, // Requires a street value up to 100 characters.
    [property: Required, StringLength(80)] string City, // Requires a city value up to 80 characters.
    [property: Required, RegularExpression("^[A-Z]{2}$", ErrorMessage = "Use a two-letter ISO country code, for example US or IN.")] string CountryCode, // Requires a two-letter uppercase country code.
    [property: Required, StringLength(12, MinimumLength = 3)] string PostalCode); // Requires a postal code between 3 and 12 characters.

public sealed record OrderResponse(Guid Id, string CustomerName, int ItemCount, decimal Total); // Defines the response returned after a valid order is created.

public sealed record ProductSearchResult(int Id, string Name, string ClientVersion); // Defines one product search result row.

public sealed class EvenNumberAttribute : ValidationAttribute // Defines a custom validation attribute for even integer values.
{
    public EvenNumberAttribute() // Initializes the custom validation attribute.
    {
        ErrorMessage = "The value must be an even number."; // Sets the default validation error message.
    } // Ends the custom validation attribute constructor.

    public override bool IsValid(object? value) // Evaluates whether the supplied value satisfies the custom rule.
    {
        return value is int number && number % 2 == 0; // Accepts only integer values evenly divisible by two.
    } // Ends the custom validation logic.
} // Ends the EvenNumberAttribute class.
