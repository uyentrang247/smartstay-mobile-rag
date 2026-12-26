import 'package:flutter/foundation.dart';

import '../../../core/services/voice_service.dart';
import '../models/chat_models.dart';
import '../repositories/chat_repository.dart';

class ChatViewModel extends ChangeNotifier {
  ChatViewModel(
    this._repository,
    this._voiceService, {
    this.isGuestMode = false,
  }) : _suggestedFollowUps = List<String>.from(
          isGuestMode ? guestSuggestions : defaultSuggestions,
        );

  final ChatRepository _repository;
  final VoiceService _voiceService;
  final bool isGuestMode;

  static const List<String> defaultSuggestions = [
    'Tôi đang ở phòng nào?',
    'Giờ đóng cổng là mấy giờ?',
    'Giá điện nước và phí dịch vụ?',
    'Quy định gửi xe và thú cưng?',
  ];

  static const List<String> guestSuggestions = [
    'Cách đăng ký thuê phòng như thế nào?',
    'Khu trọ nào đang còn phòng trống?',
    'Có phòng nào giá dưới 2tr5 không?',
    'So sánh giá điện nước các khu trọ?',
  ];

  final List<ChatTurn> _turns = [];
  bool _isLoading = false;
  bool _isSending = false;
  bool _isListening = false;
  String? _pendingQuestion;
  String? _errorMessage;
  String? _voiceNotice;
  List<String> _suggestedFollowUps;

  List<ChatTurn> get turns => List.unmodifiable(_turns);
  bool get isLoading => _isLoading;
  bool get isSending => _isSending;
  bool get isListening => _isListening;
  String? get pendingQuestion => _pendingQuestion;
  String? get errorMessage => _errorMessage;
  String? get voiceNotice => _voiceNotice;
  List<String> get suggestedFollowUps => List.unmodifiable(_suggestedFollowUps);

  Future<void> loadHistory() async {
    if (isGuestMode) return;
    _isLoading = true;
    _errorMessage = null;
    notifyListeners();

    try {
      final items = await _repository.getHistory();
      _turns
        ..clear()
        ..addAll(items.reversed);
    } catch (e) {
      _errorMessage = _cleanMessage(e);
    } finally {
      _isLoading = false;
      notifyListeners();
    }
  }

  Future<bool> sendQuestion(String rawText) async {
    final question = rawText.trim();
    if (question.isEmpty || _isSending) return false;

    final previousQuestion = _turns.isNotEmpty ? _turns.last.question : null;
    _pendingQuestion = question;
    _isSending = true;
    _errorMessage = null;
    _voiceNotice = null;
    notifyListeners();

    try {
      final response = isGuestMode
          ? await _repository.askGuest(
              question: question,
              previousQuestion: previousQuestion,
            )
          : await _repository.ask(
              question: question,
              previousQuestion: previousQuestion,
            );
      _turns.add(
        ChatTurn(
          id: DateTime.now().microsecondsSinceEpoch,
          question: question,
          answer: response.answer,
          provider: response.provider,
          latencyMs: response.latencyMs,
          cacheHit: response.cacheHit,
          isGrounded: response.isGrounded,
          citations: response.citations,
          createdAt: DateTime.now(),
        ),
      );
      if (response.suggestedFollowUps.isNotEmpty) {
        _suggestedFollowUps = response.suggestedFollowUps;
      }
      return true;
    } catch (e) {
      _errorMessage = _cleanMessage(e);
      return false;
    } finally {
      _pendingQuestion = null;
      _isSending = false;
      notifyListeners();
    }
  }

  Future<void> clearConversation() async {
    _errorMessage = null;
    notifyListeners();
    try {
      if (!isGuestMode) {
        await _repository.clearHistory();
      }
      _turns.clear();
      _suggestedFollowUps = List<String>.from(
        isGuestMode ? guestSuggestions : defaultSuggestions,
      );
    } catch (e) {
      _errorMessage = _cleanMessage(e);
    } finally {
      notifyListeners();
    }
  }

  Future<void> toggleVoiceListening(
    void Function(String recognizedText) onRecognized,
  ) async {
    if (_isListening) {
      await _voiceService.stopListening();
      _isListening = false;
      notifyListeners();
      return;
    }

    _voiceNotice = null;
    _isListening = true;
    notifyListeners();

    final started = await _voiceService.startListening(
      onResult: onRecognized,
      onError: (message) {
        _isListening = false;
        _voiceNotice = message;
        notifyListeners();
      },
      onDone: () {
        if (_isListening) {
          _isListening = false;
          notifyListeners();
        }
      },
    );

    if (!started) {
      _isListening = false;
      notifyListeners();
    }
  }

  void dismissVoiceNotice() {
    if (_voiceNotice == null) return;
    _voiceNotice = null;
    notifyListeners();
  }

  String _cleanMessage(Object error) =>
      error.toString().replaceFirst('Exception: ', '').trim();
}
