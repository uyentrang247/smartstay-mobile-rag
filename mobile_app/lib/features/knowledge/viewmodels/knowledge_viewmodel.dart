import 'package:flutter/foundation.dart';

import '../../../core/services/file_picker_service.dart';
import '../models/knowledge_models.dart';
import '../repositories/knowledge_repository.dart';

class KnowledgeViewModel extends ChangeNotifier {
  KnowledgeViewModel(this._repository, this._filePicker);

  final KnowledgeRepository _repository;
  final KnowledgeFilePicker _filePicker;

  List<KnowledgeDocument> _documents = [];
  KnowledgeStats? _stats;
  List<UnansweredQuestion> _unansweredQuestions = [];
  bool _includeArchived = false;
  String _selectedStrategy = 'StructureAware';
  bool _isLoading = false;
  bool _isSubmitting = false;
  String? _errorMessage;
  String? _statusMessage;

  List<KnowledgeDocument> get documents => List.unmodifiable(_documents);
  KnowledgeStats? get stats => _stats;
  List<UnansweredQuestion> get unansweredQuestions =>
      List.unmodifiable(_unansweredQuestions);
  bool get includeArchived => _includeArchived;
  String get selectedStrategy => _selectedStrategy;
  bool get isLoading => _isLoading;
  bool get isSubmitting => _isSubmitting;
  String? get errorMessage => _errorMessage;
  String? get statusMessage => _statusMessage;

  Future<void> loadAll() async {
    _isLoading = true;
    _errorMessage = null;
    notifyListeners();

    try {
      final docs =
          await _repository.listDocuments(includeArchived: _includeArchived);
      final stats = await _repository.getStats();
      final unanswered = await _repository.getUnanswered();
      _documents = docs;
      _stats = stats;
      _unansweredQuestions = unanswered;
    } catch (e) {
      _errorMessage = _cleanMessage(e);
    } finally {
      _isLoading = false;
      notifyListeners();
    }
  }

  void setChunkStrategy(String strategy) {
    if (_selectedStrategy == strategy) return;
    _selectedStrategy = strategy;
    notifyListeners();
  }

  Future<void> toggleIncludeArchived(bool value) async {
    _includeArchived = value;
    await loadAll();
  }

  Future<bool> pickAndUploadFile({
    String? title,
    String category = 'NOI_QUY',
  }) async {
    _errorMessage = null;
    _statusMessage = null;
    final picked = await _filePicker.pickDocument();
    if (picked == null) return false;

    _isSubmitting = true;
    notifyListeners();

    try {
      final doc = await _repository.uploadFile(
        file: picked,
        title: title,
        category: category,
        chunkStrategy: _selectedStrategy,
      );
      _statusMessage =
          'Đã nạp "${doc.title}" (v${doc.version}, ${doc.chunkCount} đoạn).';
      await loadAll();
      return true;
    } catch (e) {
      _errorMessage = _cleanMessage(e);
      notifyListeners();
      return false;
    } finally {
      _isSubmitting = false;
      notifyListeners();
    }
  }

  Future<bool> ingestText({
    required String title,
    required String content,
    String category = 'NOI_QUY',
    String? chunkStrategy,
  }) async {
    _isSubmitting = true;
    _errorMessage = null;
    _statusMessage = null;
    notifyListeners();

    try {
      final doc = await _repository.ingestText(
        title: title,
        content: content,
        category: category,
        chunkStrategy: chunkStrategy ?? _selectedStrategy,
      );
      _statusMessage =
          'Đã lưu "${doc.title}" (v${doc.version}, ${doc.chunkCount} đoạn).';
      await loadAll();
      return true;
    } catch (e) {
      _errorMessage = _cleanMessage(e);
      notifyListeners();
      return false;
    } finally {
      _isSubmitting = false;
      notifyListeners();
    }
  }

  Future<KnowledgeDocumentDetail?> loadDocumentDetail(int id) async {
    _errorMessage = null;
    try {
      return await _repository.getDocumentDetail(id);
    } catch (e) {
      _errorMessage = _cleanMessage(e);
      notifyListeners();
      return null;
    }
  }

  Future<bool> deleteDocument(int id) async {
    _isSubmitting = true;
    _errorMessage = null;
    _statusMessage = null;
    notifyListeners();

    try {
      await _repository.deleteDocument(id);
      _statusMessage = 'Đã xóa tài liệu và làm sạch chỉ mục vector/FTS5.';
      await loadAll();
      return true;
    } catch (e) {
      _errorMessage = _cleanMessage(e);
      notifyListeners();
      return false;
    } finally {
      _isSubmitting = false;
      notifyListeners();
    }
  }

  void clearMessages() {
    _errorMessage = null;
    _statusMessage = null;
    notifyListeners();
  }

  String _cleanMessage(Object error) =>
      error.toString().replaceFirst('Exception: ', '').trim();
}
