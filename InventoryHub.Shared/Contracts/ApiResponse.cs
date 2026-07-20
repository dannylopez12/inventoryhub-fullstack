namespace InventoryHub.Shared.Contracts;

/// <summary>
/// Envoltorio único para todas las respuestas de la API. Da al front-end una forma
/// predecible de distinguir éxito de error sin inspeccionar el código HTTP a mano,
/// y deja espacio para metadatos (paginación, marca de tiempo) sin romper el contrato.
/// </summary>
public class ApiResponse<T>
{
    public bool Success { get; set; }
    public T? Data { get; set; }
    public ApiError? Error { get; set; }
    public ResponseMeta Meta { get; set; } = new();

    public static ApiResponse<T> Ok(T data, ResponseMeta? meta = null) =>
        new() { Success = true, Data = data, Meta = meta ?? new ResponseMeta() };

    public static ApiResponse<T> Fail(string code, string message) =>
        new() { Success = false, Error = new ApiError { Code = code, Message = message } };
}

public class ApiError
{
    public required string Code { get; set; }
    public required string Message { get; set; }

    /// <summary>Errores por campo, cuando el fallo es de validación.</summary>
    public Dictionary<string, string[]>? Details { get; set; }
}

public class ResponseMeta
{
    public int Count { get; set; }
    public DateTimeOffset GeneratedAt { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>Indica si la respuesta se sirvió desde caché. Útil para depurar el rendimiento.</summary>
    public bool FromCache { get; set; }
}
