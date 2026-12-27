class AvailableRoom {
  const AvailableRoom({
    required this.id,
    required this.code,
    required this.floor,
    required this.capacity,
    required this.rent,
    required this.deposit,
  });
  final int id;
  final String code;
  final int floor;
  final int capacity;
  final num rent;
  final num deposit;

  factory AvailableRoom.fromJson(Map<String, dynamic> json) => AvailableRoom(
    id: json['id'] as int,
    code: json['code'] as String,
    floor: json['floor'] as int,
    capacity: json['capacity'] as int,
    rent: json['rent'] as num,
    deposit: json['deposit'] as num,
  );
}

class ContractSummary {
  const ContractSummary({
    required this.id,
    required this.roomCode,
    required this.tenantName,
    required this.tenantPhone,
    required this.startDate,
    required this.endDate,
    required this.rent,
    required this.status,
  });
  final int id;
  final String roomCode;
  final String tenantName;
  final String tenantPhone;
  final DateTime startDate;
  final DateTime endDate;
  final num rent;
  final String status;

  bool get isActive => status == 'ACTIVE';

  /// Đã qua ngày kết thúc nhưng chủ trọ chưa gia hạn hoặc kết thúc.
  bool get isOverdue {
    final now = DateTime.now();
    return isActive && endDate.isBefore(DateTime(now.year, now.month, now.day));
  }

  factory ContractSummary.fromJson(Map<String, dynamic> json) => ContractSummary(
    id: json['id'] as int,
    roomCode: json['roomCode'] as String,
    tenantName: json['tenantName'] as String,
    tenantPhone: json['tenantPhone'] as String,
    startDate: DateTime.parse(json['startDate'] as String),
    endDate: DateTime.parse(json['endDate'] as String),
    rent: json['rent'] as num,
    status: json['status'] as String,
  );
}

class ContractMember {
  const ContractMember({
    required this.id,
    required this.fullName,
    required this.citizenId,
    required this.phone,
    required this.hasFrontImage,
    required this.hasBackImage,
  });
  final int id;
  final String fullName;
  final String citizenId;
  final String phone;
  final bool hasFrontImage;
  final bool hasBackImage;

  factory ContractMember.fromJson(Map<String, dynamic> json) => ContractMember(
    id: json['id'] as int,
    fullName: json['fullName'] as String,
    citizenId: json['citizenId'] as String,
    phone: json['phone'] as String,
    hasFrontImage: json['hasFrontImage'] as bool,
    hasBackImage: json['hasBackImage'] as bool,
  );
}

class ContractDetail {
  const ContractDetail({
    required this.id,
    required this.roomCode,
    required this.floor,
    required this.capacity,
    required this.hostelName,
    required this.tenantName,
    required this.tenantPhone,
    required this.tenantEmail,
    required this.citizenId,
    required this.hasFrontImage,
    required this.hasBackImage,
    required this.startDate,
    required this.endDate,
    required this.rent,
    required this.deposit,
    required this.initialElectricity,
    required this.initialWater,
    required this.status,
    required this.members,
  });
  final int id;
  final String roomCode;
  final int floor;
  final int capacity;
  final String hostelName;
  final String tenantName;
  final String tenantPhone;
  final String tenantEmail;
  final String citizenId;
  final bool hasFrontImage;
  final bool hasBackImage;
  final DateTime startDate;
  final DateTime endDate;
  final num rent;
  final num deposit;
  final int initialElectricity;
  final int initialWater;
  final String status;
  final List<ContractMember> members;

  bool get isActive => status == 'ACTIVE';

  /// Người đứng tên hợp đồng cũng tính là một người ở.
  int get occupants => members.length + 1;
  bool get isFull => occupants >= capacity;

  factory ContractDetail.fromJson(Map<String, dynamic> json) => ContractDetail(
    id: json['id'] as int,
    roomCode: json['roomCode'] as String,
    floor: json['floor'] as int,
    capacity: json['capacity'] as int,
    hostelName: json['hostelName'] as String,
    tenantName: json['tenantName'] as String,
    tenantPhone: json['tenantPhone'] as String,
    tenantEmail: json['tenantEmail'] as String,
    citizenId: json['citizenId'] as String,
    hasFrontImage: json['hasFrontImage'] as bool,
    hasBackImage: json['hasBackImage'] as bool,
    startDate: DateTime.parse(json['startDate'] as String),
    endDate: DateTime.parse(json['endDate'] as String),
    rent: json['rent'] as num,
    deposit: json['deposit'] as num,
    initialElectricity: json['initialElectricity'] as int,
    initialWater: json['initialWater'] as int,
    status: json['status'] as String,
    members: (json['members'] as List)
        .map((item) => ContractMember.fromJson(item as Map<String, dynamic>))
        .toList(),
  );
}

class CreateContractResult {
  const CreateContractResult({
    required this.contractId,
    required this.isNewAccount,
    required this.emailSent,
    required this.loginPhone,
    required this.temporaryPassword,
  });
  final int contractId;
  final bool isNewAccount;
  final bool emailSent;
  final String loginPhone;

  /// Chỉ có khi vừa tạo tài khoản mới mà email không gửi được.
  final String? temporaryPassword;

  factory CreateContractResult.fromJson(Map<String, dynamic> json) => CreateContractResult(
    contractId: json['contractId'] as int,
    isNewAccount: json['isNewAccount'] as bool,
    emailSent: json['emailSent'] as bool,
    loginPhone: json['loginPhone'] as String,
    temporaryPassword: json['temporaryPassword'] as String?,
  );
}

/// Cảnh báo nợ khi kết thúc hợp đồng mà còn hóa đơn chưa thu.
class UnpaidWarning {
  const UnpaidWarning({required this.count, required this.total});
  final int count;
  final num total;
}
