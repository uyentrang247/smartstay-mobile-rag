class MyHostelModel {
  final int id;
  final String name;
  final String address;
  final String phone;
  final double latitude;
  final double longitude;
  final double electricityPrice;
  final double waterPrice;
  final double serviceFee;

  MyHostelModel({
    required this.id,
    required this.name,
    required this.address,
    required this.phone,
    required this.latitude,
    required this.longitude,
    required this.electricityPrice,
    required this.waterPrice,
    required this.serviceFee,
  });

  factory MyHostelModel.fromJson(Map<String, dynamic> json) => MyHostelModel(
        id: json['id'] as int,
        name: json['name'] as String? ?? '',
        address: json['address'] as String? ?? '',
        phone: json['phone'] as String? ?? '',
        latitude: (json['latitude'] as num).toDouble(),
        longitude: (json['longitude'] as num).toDouble(),
        electricityPrice: (json['electricityPrice'] as num).toDouble(),
        waterPrice: (json['waterPrice'] as num).toDouble(),
        serviceFee: (json['serviceFee'] as num).toDouble(),
      );

  Map<String, dynamic> toUpdateJson() => {
        'name': name,
        'address': address,
        'phone': phone,
        'latitude': latitude,
        'longitude': longitude,
        'electricityPrice': electricityPrice,
        'waterPrice': waterPrice,
        'serviceFee': serviceFee,
      };
}

class UpsertRoomPayload {
  final String code;
  final int floor;
  final double area;
  final double rent;
  final double deposit;
  final int capacity;
  final String amenities;

  UpsertRoomPayload({
    required this.code,
    required this.floor,
    required this.area,
    required this.rent,
    required this.deposit,
    required this.capacity,
    required this.amenities,
  });

  Map<String, dynamic> toJson() => {
        'code': code,
        'floor': floor,
        'area': area,
        'rent': rent,
        'deposit': deposit,
        'capacity': capacity,
        'amenities': amenities,
      };
}