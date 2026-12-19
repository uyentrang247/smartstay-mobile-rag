namespace RentalManagement.MobileApi.Common;

public class ApiResponse<T>
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public T? Data { get; set; }
    public int StatusCode { get; set; } = 200;

    public static ApiResponse<T> Ok(T? data, string message = "Thành công.", int statusCode = 200) =>
        new() { Success = true, Message = message, Data = data, StatusCode = statusCode };

    public static ApiResponse<T> Fail(string message, int statusCode = 400) =>
        new() { Success = false, Message = message, Data = default, StatusCode = statusCode };
}
