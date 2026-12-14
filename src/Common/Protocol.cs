namespace Common;

/// <summary>Hằng số dùng chung cho cả client và server. Tên message khớp bảng ở mục "Đặc tả giao thức" của báo cáo.</summary>
public static class Protocol
{
    public const int DefaultPort = 5000;

    /// <summary>Giới hạn kích thước một gói tin (byte), chống gói tin hỏng hoặc độc hại làm tràn bộ nhớ.</summary>
    public const int MaxFrameSize = 8 * 1024 * 1024;
}

public static class MessageTypes
{
    // Chức năng thêm cho Chủ hộ (chỉ đọc dữ liệu) - xem Server/Handlers/OwnerHandlers.cs
    public const string GetOrders = "GET_ORDERS";
    public const string OrderList = "ORDER_LIST";
    public const string GetOrderDetail = "GET_ORDER_DETAIL";
    public const string OrderDetail = "ORDER_DETAIL";
    public const string GetImports = "GET_IMPORTS";
    public const string ImportList = "IMPORT_LIST";
    public const string GetSessions = "GET_SESSIONS";
    public const string SessionList = "SESSION_LIST";
    public const string GetLoginLog = "GET_LOGIN_LOG";
    public const string LoginLog = "LOGIN_LOG";

    // Kết ca giữa ngày / cuối ngày
    public const string GetShiftSummary = "GET_SHIFT_SUMMARY";
    public const string ShiftSummary = "SHIFT_SUMMARY";
    public const string CloseShift = "CLOSE_SHIFT";
    public const string ShiftClosed = "SHIFT_CLOSED";
    public const string GetShifts = "GET_SHIFTS";
    public const string ShiftList = "SHIFT_LIST";

    // F1
    public const string Login = "LOGIN";
    public const string LoginOk = "LOGIN_OK";
    public const string Logout = "LOGOUT";
    // F2
    public const string GetProducts = "GET_PRODUCTS";
    public const string ProductList = "PRODUCT_LIST";
    public const string SaveProduct = "SAVE_PRODUCT";
    public const string DeleteProduct = "DELETE_PRODUCT";
    // F3
    public const string ImportStock = "IMPORT_STOCK";
    // F4, F5, F6
    public const string CreateOrder = "CREATE_ORDER";
    public const string OrderOk = "ORDER_OK";
    // F7
    public const string GetReport = "GET_REPORT";
    public const string ReportData = "REPORT_DATA";
    // F8
    public const string SaveUser = "SAVE_USER";
    // F6 công nợ, F8 nhân viên (TV2)
    public const string GetUsers = "GET_USERS";
    public const string UserList = "USER_LIST";
    public const string SaveUserOk = "SAVE_USER_OK";
    public const string GetCustomers = "GET_CUSTOMERS";
    public const string CustomerList = "CUSTOMER_LIST";
    public const string SaveCustomer = "SAVE_CUSTOMER";
    public const string SaveCustomerOk = "SAVE_CUSTOMER_OK";
    public const string GetDebts = "GET_DEBTS";
    public const string DebtList = "DEBT_LIST";
    public const string GetDebtDetail = "GET_DEBT_DETAIL";
    public const string DebtDetail = "DEBT_DETAIL";
    public const string PayDebt = "PAY_DEBT";
    public const string PayDebtOk = "PAY_DEBT_OK";
    // Server đẩy xuống client
    public const string StockUpdated = "STOCK_UPDATED";
    public const string NewOrderNotify = "NEW_ORDER_NOTIFY";
    // Giữ kết nối, lỗi
    public const string Ping = "PING";
    public const string Pong = "PONG";
    public const string Error = "ERROR";
}

/// <summary>Giá trị trường role trong LOGIN_OK.</summary>
public static class Roles
{
    public const string ChuHo = "ChuHo";      // Chủ hộ
    public const string ThuNgan = "ThuNgan";  // Thu ngân
}

public static class ErrorCodes
{
    public const string NotLoggedIn = "NOT_LOGGED_IN";
    public const string Forbidden = "FORBIDDEN";
    public const string UnknownType = "UNKNOWN_TYPE";
    public const string BadRequest = "BAD_REQUEST";
    public const string Internal = "INTERNAL";
}