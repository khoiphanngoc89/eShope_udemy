namespace eShop.ApiGateway.Errors;

public sealed record GatewayErrorResponse(GatewayError Error);
public sealed record GatewayError(string Code, string Message, string? TraceId);
