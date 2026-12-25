import 'package:flutter/material.dart';

import '../models/maintenance.dart';

class MaintenanceStatusChip extends StatelessWidget {
  const MaintenanceStatusChip({super.key, required this.status});
  final String status;

  @override
  Widget build(BuildContext context) {
    final color = switch (status) {
      'PENDING' => const Color(0xFF9A5B00),
      'IN_PROGRESS' => const Color(0xFF1D5FA8),
      'COMPLETED' => const Color(0xFF087766),
      _ => const Color(0xFF5F6B69),
    };
    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 4),
      decoration: BoxDecoration(color: color.withValues(alpha: 0.12), borderRadius: BorderRadius.circular(20)),
      child: Text(
        maintenanceStatuses[status] ?? status,
        style: TextStyle(color: color, fontSize: 12, fontWeight: FontWeight.w600),
      ),
    );
  }
}
