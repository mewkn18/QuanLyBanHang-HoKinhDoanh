namespace Common.Protocol
{
    public static class MessageType
    {
        // Hệ thống & Giữ kết nối
        public const string PING = "PING";
        public const string PONG = "PONG";
        public const string ERROR = "ERROR";

        // F1: Xác thực
        public const string LOGIN = "LOGIN";
        public const string LOGIN_OK = "LOGIN_OK";
        public const string LOGOUT = "LOGOUT";

        // Bán hàng & Thông báo đẩy (Server Push)
        public const string CREATE_ORDER = "CREATE_ORDER";
        public const string STOCK_UPDATED = "STOCK_UPDATED";
        public const string NEW_ORDER_NOTIFY = "NEW_ORDER_NOTIFY";

        // F2 & F3: Sản phẩm & Kho
        public const string GET_PRODUCTS = "GET_PRODUCTS";
        public const string SAVE_PRODUCT = "SAVE_PRODUCT";
        public const string DELETE_PRODUCT = "DELETE_PRODUCT";
        public const string IMPORT_STOCK = "IMPORT_STOCK";

        // F6, F7, F8: Công nợ, Báo cáo, Nhân viên
        public const string GET_DEBTS = "GET_DEBTS";
        public const string PAY_DEBT = "PAY_DEBT";
        public const string GET_REPORT = "GET_REPORT";
        public const string SAVE_USER = "SAVE_USER";
    }
}