namespace UsersOrders.Api.Errors;

public class NotFoundException(string message) : Exception(message);

// Version mismatch or unique-key violation
public class ConflictException(string message) : Exception(message);

public class BadRequestException(string message) : Exception(message);
