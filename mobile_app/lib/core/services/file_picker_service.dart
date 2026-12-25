import 'dart:typed_data';
import 'package:file_picker/file_picker.dart';

class PickedKnowledgeFile {
  const PickedKnowledgeFile({
    required this.fileName,
    this.path,
    this.bytes,
  });

  final String fileName;
  final String? path;
  final Uint8List? bytes;
}

/// Giao diện chọn tệp nội quy (.docx, .pdf, .md, .txt) để upload lên RAG Knowledge Hub.
abstract class KnowledgeFilePicker {
  Future<PickedKnowledgeFile?> pickDocument();
}

class PlatformKnowledgeFilePicker implements KnowledgeFilePicker {
  static const List<String> allowedExtensions = ['docx', 'pdf', 'md', 'txt'];

  @override
  Future<PickedKnowledgeFile?> pickDocument() async {
    final files = await FilePicker.pickFiles(
      type: FileType.custom,
      allowedExtensions: allowedExtensions,
    );
    if (files.isEmpty) return null;

    final file = files.first;
    final bytes = await file.readAsBytes();
    return PickedKnowledgeFile(
      fileName: file.name,
      path: file.path,
      bytes: bytes,
    );
  }
}
