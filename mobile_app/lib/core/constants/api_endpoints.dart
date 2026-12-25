class ApiEndpoints {
  static const String health = '/api/health';

  // Auth
  static const String login = '/api/auth/login';
  static const String me = '/api/auth/me';
  static const String changePassword = '/api/auth/change-password';

  // Hostels & Discovery (GPS + Haversine)
  static const String hostels = '/api/hostels';
  static const String nearbyHostels = '/api/hostels/nearby';
  static const String landmarks = '/api/hostels/landmarks';

  // Rooms
  static const String rooms = '/api/rooms';

  // Contracts & Roommates
  static const String contracts = '/api/contracts';

  // Billing & VietQR
  static const String meterReadings = '/api/meter-readings';
  static const String invoices = '/api/invoices';

  // Maintenance & Notifications
  static const String maintenanceTickets = '/api/maintenance-tickets';
  static const String notifications = '/api/notifications';

  // RAG Knowledge & Chatbot
  static const String ragDocuments = '/api/rag/documents';
  static const String ragAsk = '/api/rag/ask';
  static const String ragGuestAsk = '/api/rag/guest/ask';
  static const String ragHistory = '/api/rag/history';
  static const String ragEvaluate = '/api/rag/evaluate';
}
