class GeocodedPlace {
  final String displayName;
  final double latitude;
  final double longitude;

  const GeocodedPlace({
    required this.displayName,
    required this.latitude,
    required this.longitude,
  });
}

class LandmarkModel {
  final int id;
  final String name;
  final double latitude;
  final double longitude;

  LandmarkModel({
    required this.id,
    required this.name,
    required this.latitude,
    required this.longitude,
  });

  factory LandmarkModel.fromJson(Map<String, dynamic> json) => LandmarkModel(
        id: json['id'] as int,
        name: json['name'] as String? ?? '',
        latitude: (json['latitude'] as num).toDouble(),
        longitude: (json['longitude'] as num).toDouble(),
      );
}

class NearbyHostelModel {
  final int id;
  final String name;
  final String address;
  final String phone;
  final double latitude;
  final double longitude;
  final double electricityPrice;
  final double waterPrice;
  final double serviceFee;
  final double distanceKm;
  final int availableRoomCount;
  final double? minRent;
  final double? maxRent;

  NearbyHostelModel({
    required this.id,
    required this.name,
    required this.address,
    required this.phone,
    required this.latitude,
    required this.longitude,
    this.electricityPrice = 0,
    this.waterPrice = 0,
    this.serviceFee = 0,
    required this.distanceKm,
    required this.availableRoomCount,
    this.minRent,
    this.maxRent,
  });

  factory NearbyHostelModel.fromJson(Map<String, dynamic> json) => NearbyHostelModel(
        id: json['id'] as int,
        name: json['name'] as String? ?? '',
        address: json['address'] as String? ?? '',
        phone: json['phone'] as String? ?? '',
        latitude: (json['latitude'] as num).toDouble(),
        longitude: (json['longitude'] as num).toDouble(),
        electricityPrice: (json['electricityPrice'] as num?)?.toDouble() ?? 0,
        waterPrice: (json['waterPrice'] as num?)?.toDouble() ?? 0,
        serviceFee: (json['serviceFee'] as num?)?.toDouble() ?? 0,
        distanceKm: (json['distanceKm'] as num).toDouble(),
        availableRoomCount: json['availableRoomCount'] as int? ?? 0,
        minRent: (json['minRent'] as num?)?.toDouble(),
        maxRent: (json['maxRent'] as num?)?.toDouble(),
      );
}

class RoomImageModel {
  final int id;
  final String path;
  final int sortOrder;

  RoomImageModel({required this.id, required this.path, required this.sortOrder});

  factory RoomImageModel.fromJson(Map<String, dynamic> json) => RoomImageModel(
        id: json['id'] as int,
        path: json['path'] as String? ?? '',
        sortOrder: json['sortOrder'] as int? ?? 0,
      );
}

class RoomSummaryModel {
  final int id;
  final int hostelId;
  final String hostelName;
  final String code;
  final int floor;
  final double area;
  final double rent;
  final double deposit;
  final int capacity;
  final String amenities;
  final String status;
  final String? thumbnailPath;
  final List<RoomImageModel> images;

  RoomSummaryModel({
    required this.id,
    required this.hostelId,
    required this.hostelName,
    required this.code,
    required this.floor,
    required this.area,
    required this.rent,
    required this.deposit,
    required this.capacity,
    required this.amenities,
    required this.status,
    this.thumbnailPath,
    required this.images,
  });

  factory RoomSummaryModel.fromJson(Map<String, dynamic> json) => RoomSummaryModel(
        id: json['id'] as int,
        hostelId: json['hostelId'] as int,
        hostelName: json['hostelName'] as String? ?? '',
        code: json['code'] as String? ?? '',
        floor: json['floor'] as int? ?? 1,
        area: (json['area'] as num).toDouble(),
        rent: (json['rent'] as num).toDouble(),
        deposit: (json['deposit'] as num).toDouble(),
        capacity: json['capacity'] as int? ?? 1,
        amenities: json['amenities'] as String? ?? '',
        status: json['status'] as String? ?? 'AVAILABLE',
        thumbnailPath: json['thumbnailPath'] as String?,
        images: (json['images'] as List<dynamic>? ?? [])
            .map((e) => RoomImageModel.fromJson(e as Map<String, dynamic>))
            .toList(),
      );
}

class RoomDetailModel {
  final int id;
  final String hostelName;
  final String hostelAddress;
  final String hostelPhone;
  final double latitude;
  final double longitude;
  final double electricityPrice;
  final double waterPrice;
  final double serviceFee;
  final String code;
  final int floor;
  final double area;
  final double rent;
  final double deposit;
  final int capacity;
  final String amenities;
  final String status;
  final List<RoomImageModel> images;

  RoomDetailModel({
    required this.id,
    required this.hostelName,
    required this.hostelAddress,
    required this.hostelPhone,
    required this.latitude,
    required this.longitude,
    this.electricityPrice = 0,
    this.waterPrice = 0,
    this.serviceFee = 0,
    required this.code,
    required this.floor,
    required this.area,
    required this.rent,
    required this.deposit,
    required this.capacity,
    required this.amenities,
    required this.status,
    required this.images,
  });

  factory RoomDetailModel.fromJson(Map<String, dynamic> json) => RoomDetailModel(
        id: json['id'] as int,
        hostelName: json['hostelName'] as String? ?? '',
        hostelAddress: json['hostelAddress'] as String? ?? '',
        hostelPhone: json['hostelPhone'] as String? ?? '',
        latitude: (json['latitude'] as num).toDouble(),
        longitude: (json['longitude'] as num).toDouble(),
        electricityPrice: (json['electricityPrice'] as num?)?.toDouble() ?? 0,
        waterPrice: (json['waterPrice'] as num?)?.toDouble() ?? 0,
        serviceFee: (json['serviceFee'] as num?)?.toDouble() ?? 0,
        code: json['code'] as String? ?? '',
        floor: json['floor'] as int? ?? 1,
        area: (json['area'] as num).toDouble(),
        rent: (json['rent'] as num).toDouble(),
        deposit: (json['deposit'] as num).toDouble(),
        capacity: json['capacity'] as int? ?? 1,
        amenities: json['amenities'] as String? ?? '',
        status: json['status'] as String? ?? 'AVAILABLE',
        images: (json['images'] as List<dynamic>? ?? [])
            .map((e) => RoomImageModel.fromJson(e as Map<String, dynamic>))
            .toList(),
      );
}