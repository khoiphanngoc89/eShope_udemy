using System.Net;
using BuildingBlock.Core.Exceptions;
using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace BuildingBlock.Core.Extensions;

public static class EndpointExceptionExtension
{
    public static RouteHandlerBuilder WithException(this RouteHandlerBuilder builder, Func<Exception, IResult?>? func = null)
    {
        return builder.AddEndpointFilter(async (context, next) =>
        {
            try
            {
                return await next(context);
            }
            catch (NotFoundException ex)
            {
                return Results.NotFound(new { message = ex.Message });
            }
            catch (ValidationException ex)
            {
                return Results.BadRequest(new { message = ex.Message });
            }
            catch (ServiceUnavailableException ex)
            {
                return Results.Json(new { message = ex.Message }, statusCode: (int)HttpStatusCode.ServiceUnavailable);
            }
            catch (Exception ex)
            {
                var result = func?.Invoke(ex);
                if (result is not null)
                {
                    return result;
                }

                return Results.Problem(ex.Message, statusCode: (int)HttpStatusCode.InternalServerError);
            }
        });
    }
}