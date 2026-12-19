import 'package:flutter/material.dart';
import 'core/theme/app_theme.dart';

class RentalManagementApp extends StatelessWidget {
  const RentalManagementApp({super.key});

  @override
  Widget build(BuildContext context) {
    return MaterialApp(
      title: 'Quản Lý Phòng Trọ AI',
      debugShowCheckedModeBanner: false,
      theme: AppTheme.lightTheme,
      home: const Scaffold(
        body: Center(
          child: Text('Rental Management Mobile App (MVVM + Hybrid RAG)'),
        ),
      ),
    );
  }
}
