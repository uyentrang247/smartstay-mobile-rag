const maxMaintenanceImages = 3;

const maintenanceCategories = {
  'ELECTRIC': 'Điện',
  'WATER': 'Nước',
  'FURNITURE': 'Đồ đạc',
  'LOCK': 'Cửa, khóa',
  'INTERNET': 'Internet',
  'OTHER': 'Khác',
};

const maintenanceStatuses = {
  'PENDING': 'Mới gửi',
  'IN_PROGRESS': 'Đang xử lý',
  'COMPLETED': 'Hoàn tất',
  'CANCELLED': 'Đã hủy',
};

class MaintenanceSummary {
  const MaintenanceSummary({
    required this.id,
    required this.roomCode,
    required this.tenantName,
    required this.category,
    required this.description,
    required this.status,
    required this.imageCount,
    required this.createdAt,
  });
  final int id;
  final String roomCode;
  final String tenantName;
  final String category;
  final String description;
  final String status;
  final int imageCount;
  final DateTime createdAt;

  factory MaintenanceSummary.fromJson(Map<String, dynamic> json) => MaintenanceSummary(
    id: json['id'] as int,
    roomCode: json['roomCode'] as String,
    tenantName: json['tenantName'] as String,
    category: json['category'] as String,
    description: json['description'] as String,
    status: json['status'] as String,
    imageCount: json['imageCount'] as int,
    createdAt: DateTime.parse(json['createdAt'] as String).toLocal(),
  );
}

class MaintenanceDetail {
  const MaintenanceDetail({
    required this.id,
    required this.roomCode,
    required this.tenantName,
    required this.tenantPhone,
    required this.category,
    required this.description,
    required this.status,
    required this.resolutionNote,
    required this.createdAt,
    required this.updatedAt,
    required this.imageIds,
  });
  final int id;
  final String roomCode;
  final String tenantName;
  final String tenantPhone;
  final String category;
  final String description;
  final String status;
  final String? resolutionNote;
  final DateTime createdAt;
  final DateTime? updatedAt;
  final List<int> imageIds;

  bool get isPending => status == 'PENDING';
  bool get isInProgress => status == 'IN_PROGRESS';

  factory MaintenanceDetail.fromJson(Map<String, dynamic> json) => MaintenanceDetail(
    id: json['id'] as int,
    roomCode: json['roomCode'] as String,
    tenantName: json['tenantName'] as String,
    tenantPhone: json['tenantPhone'] as String,
    category: json['category'] as String,
    description: json['description'] as String,
    status: json['status'] as String,
    resolutionNote: json['resolutionNote'] as String?,
    createdAt: DateTime.parse(json['createdAt'] as String).toLocal(),
    updatedAt: json['updatedAt'] == null ? null : DateTime.parse(json['updatedAt'] as String).toLocal(),
    imageIds: (json['imageIds'] as List).cast<int>(),
  );
}

String? validateDescription(String? value) {
  final length = (value ?? '').trim().length;
  return length < 5 || length > 1000 ? 'Mô tả phải từ 5 đến 1000 ký tự.' : null;
}

String? validateResolution(String? value) {
  final length = (value ?? '').trim().length;
  return length < 2 || length > 1000 ? 'Vui lòng nhập ghi chú xử lý.' : null;
}

String formatDateTime(DateTime time) {
  String two(int value) => value.toString().padLeft(2, '0');
  return '${two(time.hour)}:${two(time.minute)} ${two(time.day)}/${two(time.month)}/${time.year}';
}
