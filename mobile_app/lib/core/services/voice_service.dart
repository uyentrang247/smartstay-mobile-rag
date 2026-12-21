import 'package:speech_to_text/speech_to_text.dart';

/// Giao diện dịch vụ nhận diện giọng nói tiếng Việt (dùng cho Chatbot RAG).
/// Cho phép inject bản giả lập khi viết Widget/ViewModel test.
abstract class VoiceService {
  bool get isListening;

  Future<bool> startListening({
    required void Function(String text) onResult,
    required void Function(String message) onError,
    void Function()? onDone,
  });

  Future<void> stopListening();
}

class SpeechToTextVoiceService implements VoiceService {
  SpeechToTextVoiceService({SpeechToText? speechToText})
      : _speech = speechToText ?? SpeechToText();

  final SpeechToText _speech;
  bool _initialized = false;
  bool _listening = false;

  @override
  bool get isListening => _listening;

  @override
  Future<bool> startListening({
    required void Function(String text) onResult,
    required void Function(String message) onError,
    void Function()? onDone,
  }) async {
    try {
      if (!_initialized) {
        _initialized = await _speech.initialize(
          onError: (error) {
            _listening = false;
            onError(
              'Không thể sử dụng microphone lúc này (${error.errorMsg}). Bạn vẫn có thể gõ chữ bình thường.',
            );
            onDone?.call();
          },
          onStatus: (status) {
            if (status == 'done' || status == 'notListening') {
              _listening = false;
              onDone?.call();
            }
          },
        );
      }

      if (!_initialized) {
        onError(
          'Thiết bị chưa cấp quyền microphone hoặc chưa hỗ trợ giọng nói. Bạn vẫn có thể gõ chữ bình thường.',
        );
        return false;
      }

      _listening = true;
      await _speech.listen(
        listenOptions: SpeechListenOptions(
          localeId: 'vi_VN',
          partialResults: true,
          cancelOnError: true,
        ),
        onResult: (result) {
          onResult(result.recognizedWords);
          if (result.finalResult) {
            _listening = false;
            onDone?.call();
          }
        },
      );
      return true;
    } catch (_) {
      _listening = false;
      onError(
        'Chưa bật được microphone. Bạn vui lòng kiểm tra quyền ứng dụng hoặc nhập câu hỏi bằng bàn phím.',
      );
      return false;
    }
  }

  @override
  Future<void> stopListening() async {
    _listening = false;
    try {
      await _speech.stop();
    } catch (_) {
      // Bỏ qua lỗi dừng micro khi plugin chưa sẵn sàng.
    }
  }
}
