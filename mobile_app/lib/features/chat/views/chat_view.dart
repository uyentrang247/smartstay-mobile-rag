import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:provider/provider.dart';

import '../models/chat_models.dart';
import '../viewmodels/chat_viewmodel.dart';
import '../widgets/citation_panel.dart';

class ChatView extends StatefulWidget {
  const ChatView({super.key});

  @override
  State<ChatView> createState() => _ChatViewState();
}

class _ChatViewState extends State<ChatView> {
  final TextEditingController _inputController = TextEditingController();
  final ScrollController _scrollController = ScrollController();

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (mounted) context.read<ChatViewModel>().loadHistory();
    });
  }

  @override
  void dispose() {
    _inputController.dispose();
    _scrollController.dispose();
    super.dispose();
  }

  Future<void> _submit([String? preset]) async {
    final text = preset ?? _inputController.text;
    if (text.trim().isEmpty) return;

    final vm = context.read<ChatViewModel>();
    if (preset == null) _inputController.clear();
    final future = vm.sendQuestion(text);
    _scrollToBottom();
    final ok = await future;
    if (ok && mounted) _scrollToBottom();
  }

  void _scrollToBottom() {
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (!_scrollController.hasClients) return;
      _scrollController.animateTo(
        _scrollController.position.maxScrollExtent,
        duration: const Duration(milliseconds: 220),
        curve: Curves.easeOut,
      );
    });
  }

  @override
  Widget build(BuildContext context) {
    final vm = context.watch<ChatViewModel>();

    return Scaffold(
      appBar: AppBar(
        title: Text(vm.isGuestMode ? 'Tư vấn tìm phòng' : 'Hỏi đáp nội quy'),
        actions: [
          IconButton(
            tooltip: 'Cuộc trò chuyện mới',
            onPressed: vm.isSending || vm.turns.isEmpty
                ? null
                : () => context.read<ChatViewModel>().clearConversation(),
            icon: const Icon(Icons.add_comment_outlined),
          ),
        ],
      ),
      body: Column(
        children: [
          if (vm.voiceNotice != null)
            MaterialBanner(
              content: Text(vm.voiceNotice!),
              leading: const Icon(Icons.mic_off_outlined),
              actions: [
                TextButton(
                  onPressed: () =>
                      context.read<ChatViewModel>().dismissVoiceNotice(),
                  child: const Text('Đóng'),
                ),
              ],
            ),
          if (vm.errorMessage != null)
            Container(
              width: double.infinity,
              color: const Color(0xFFFDECEC),
              padding: const EdgeInsets.symmetric(horizontal: 16, vertical: 8),
              child: Text(
                vm.errorMessage!,
                style: const TextStyle(color: Color(0xFFB42318), fontSize: 13),
              ),
            ),
          Expanded(
            child: vm.isLoading
                ? const Center(child: CircularProgressIndicator())
                : vm.turns.isEmpty && vm.pendingQuestion == null
                    ? _EmptyChatState(
                        isGuestMode: vm.isGuestMode,
                        suggestions: vm.suggestedFollowUps,
                        onSelect: _submit,
                      )
                    : ListView.builder(
                        controller: _scrollController,
                        padding: const EdgeInsets.all(16),
                        itemCount:
                            vm.turns.length + (vm.pendingQuestion != null ? 1 : 0),
                        itemBuilder: (context, index) {
                          if (index < vm.turns.length) {
                            return _TurnItem(turn: vm.turns[index]);
                          }
                          return _PendingTurnItem(
                            question: vm.pendingQuestion!,
                          );
                        },
                      ),
          ),
          if (vm.turns.isNotEmpty && vm.suggestedFollowUps.isNotEmpty)
            SizedBox(
              height: 44,
              child: ListView.separated(
                scrollDirection: Axis.horizontal,
                padding: const EdgeInsets.symmetric(horizontal: 12),
                itemCount: vm.suggestedFollowUps.length,
                separatorBuilder: (_, _) => const SizedBox(width: 8),
                itemBuilder: (context, index) {
                  final suggestion = vm.suggestedFollowUps[index];
                  return ActionChip(
                    label: Text(suggestion),
                    onPressed: vm.isSending ? null : () => _submit(suggestion),
                  );
                },
              ),
            ),
          SafeArea(
            top: false,
            child: Container(
              padding: const EdgeInsets.fromLTRB(12, 8, 12, 12),
              decoration: const BoxDecoration(
                color: Colors.white,
                border: Border(top: BorderSide(color: Color(0xFFE5E7EB))),
              ),
              child: Row(
                children: [
                  IconButton(
                    tooltip: vm.isListening ? 'Dừng ghi âm' : 'Hỏi bằng giọng nói',
                    onPressed: vm.isSending
                        ? null
                        : () => context
                                .read<ChatViewModel>()
                                .toggleVoiceListening((text) {
                              if (!mounted) return;
                              _inputController.value = TextEditingValue(
                                text: text,
                                selection: TextSelection.collapsed(
                                    offset: text.length),
                              );
                            }),
                    icon: Icon(
                      vm.isListening ? Icons.stop_circle : Icons.mic_none,
                      color: vm.isListening
                          ? const Color(0xFFD92D20)
                          : Theme.of(context).colorScheme.primary,
                    ),
                  ),
                  Expanded(
                    child: TextField(
                      controller: _inputController,
                      minLines: 1,
                      maxLines: 3,
                      textInputAction: TextInputAction.send,
                      onSubmitted: (_) => _submit(),
                      decoration: InputDecoration(
                        hintText: vm.isListening
                            ? 'Đang lắng nghe...'
                            : vm.isGuestMode
                                ? 'Hỏi phòng trống, giá thuê, điện nước...'
                                : 'Hỏi về nội quy, điện nước, giờ đóng cổng...',
                        contentPadding: const EdgeInsets.symmetric(
                          horizontal: 14,
                          vertical: 10,
                        ),
                      ),
                    ),
                  ),
                  const SizedBox(width: 8),
                  FilledButton(
                    onPressed: vm.isSending ? null : () => _submit(),
                    style: FilledButton.styleFrom(
                      padding: const EdgeInsets.all(12),
                      minimumSize: const Size(44, 44),
                    ),
                    child: vm.isSending
                        ? const SizedBox(
                            width: 18,
                            height: 18,
                            child: CircularProgressIndicator(
                              strokeWidth: 2,
                              color: Colors.white,
                            ),
                          )
                        : const Icon(Icons.send_rounded, size: 20),
                  ),
                ],
              ),
            ),
          ),
        ],
      ),
    );
  }
}

class _EmptyChatState extends StatelessWidget {
  const _EmptyChatState({
    required this.isGuestMode,
    required this.suggestions,
    required this.onSelect,
  });

  final bool isGuestMode;
  final List<String> suggestions;
  final ValueChanged<String> onSelect;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    return Center(
      child: SingleChildScrollView(
        padding: const EdgeInsets.all(24),
        child: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            Icon(
              Icons.forum_outlined,
              size: 48,
              color: theme.colorScheme.primary,
            ),
            const SizedBox(height: 12),
            Text(
              isGuestMode ? 'Tư vấn tìm phòng trọ' : 'Hỏi đáp nội quy khu trọ',
              style: theme.textTheme.titleMedium
                  ?.copyWith(fontWeight: FontWeight.w700),
            ),
            const SizedBox(height: 6),
            Text(
              isGuestMode
                  ? 'Hỏi nhanh về phòng trống, giá thuê, điện nước và nội quy công khai của các khu trọ.'
                  : 'Hỗ trợ gõ chữ hoặc giọng nói tiếng Việt, kèm trích dẫn trực tiếp từ tài liệu nội quy.',
              textAlign: TextAlign.center,
              style: theme.textTheme.bodyMedium?.copyWith(
                color: const Color(0xFF526662),
              ),
            ),
            const SizedBox(height: 16),
            Wrap(
              spacing: 8,
              runSpacing: 8,
              alignment: WrapAlignment.center,
              children: suggestions
                  .map(
                    (s) => ActionChip(
                      label: Text(s),
                      onPressed: () => onSelect(s),
                    ),
                  )
                  .toList(),
            ),
          ],
        ),
      ),
    );
  }
}

class _TurnItem extends StatelessWidget {
  const _TurnItem({required this.turn});

  final ChatTurn turn;

  @override
  Widget build(BuildContext context) {
    final primary = Theme.of(context).colorScheme.primary;
    return Padding(
      padding: const EdgeInsets.only(bottom: 16),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Align(
            alignment: Alignment.centerRight,
            child: Container(
              constraints: const BoxConstraints(maxWidth: 300),
              padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 10),
              decoration: BoxDecoration(
                color: primary,
                borderRadius: const BorderRadius.only(
                  topLeft: Radius.circular(14),
                  topRight: Radius.circular(14),
                  bottomLeft: Radius.circular(14),
                  bottomRight: Radius.circular(4),
                ),
              ),
              child: Text(
                turn.question,
                style: const TextStyle(color: Colors.white),
              ),
            ),
          ),
          const SizedBox(height: 8),
          Align(
            alignment: Alignment.centerLeft,
            child: Container(
              constraints: const BoxConstraints(maxWidth: 340),
              padding: const EdgeInsets.all(14),
              decoration: BoxDecoration(
                color: Colors.white,
                borderRadius: const BorderRadius.only(
                  topLeft: Radius.circular(14),
                  topRight: Radius.circular(14),
                  bottomRight: Radius.circular(14),
                  bottomLeft: Radius.circular(4),
                ),
                border: Border.all(
                  color: turn.isGrounded
                      ? const Color(0xFFE5E7EB)
                      : const Color(0xFFF3C6A5),
                ),
              ),
                child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Row(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Expanded(child: Text(turn.answer)),
                      IconButton(
                        tooltip: 'Sao chép câu trả lời',
                        padding: EdgeInsets.zero,
                        constraints: const BoxConstraints(
                          minWidth: 28,
                          minHeight: 28,
                        ),
                        icon: const Icon(
                          Icons.copy_rounded,
                          size: 16,
                          color: Color(0xFF5D6B68),
                        ),
                        onPressed: () async {
                          await Clipboard.setData(
                            ClipboardData(text: turn.answer),
                          );
                          if (!context.mounted) return;
                          ScaffoldMessenger.of(context).showSnackBar(
                            const SnackBar(
                              content: Text('Đã sao chép câu trả lời'),
                              duration: Duration(seconds: 1),
                            ),
                          );
                        },
                      ),
                    ],
                  ),
                  CitationPanel(turn: turn),
                ],
              ),
            ),
          ),
        ],
      ),
    );
  }
}

class _PendingTurnItem extends StatelessWidget {
  const _PendingTurnItem({required this.question});

  final String question;

  @override
  Widget build(BuildContext context) {
    final primary = Theme.of(context).colorScheme.primary;
    return Padding(
      padding: const EdgeInsets.only(bottom: 16),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Align(
            alignment: Alignment.centerRight,
            child: Container(
              constraints: const BoxConstraints(maxWidth: 300),
              padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 10),
              decoration: BoxDecoration(
                color: primary,
                borderRadius: const BorderRadius.only(
                  topLeft: Radius.circular(14),
                  topRight: Radius.circular(14),
                  bottomLeft: Radius.circular(14),
                  bottomRight: Radius.circular(4),
                ),
              ),
              child: Text(
                question,
                style: const TextStyle(color: Colors.white),
              ),
            ),
          ),
          const SizedBox(height: 8),
          Align(
            alignment: Alignment.centerLeft,
            child: Container(
              constraints: const BoxConstraints(maxWidth: 280),
              padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 12),
              decoration: BoxDecoration(
                color: Colors.white,
                borderRadius: const BorderRadius.only(
                  topLeft: Radius.circular(14),
                  topRight: Radius.circular(14),
                  bottomRight: Radius.circular(14),
                  bottomLeft: Radius.circular(4),
                ),
                border: Border.all(color: const Color(0xFFE2E8E5)),
              ),
              child: Row(
                mainAxisSize: MainAxisSize.min,
                children: [
                  SizedBox(
                    width: 14,
                    height: 14,
                    child: CircularProgressIndicator(
                      strokeWidth: 2,
                      color: primary,
                    ),
                  ),
                  const SizedBox(width: 10),
                  const Flexible(
                    child: Text(
                      'Đang tra cứu và soạn câu trả lời...',
                      style: TextStyle(
                        color: Color(0xFF5F6D68),
                        fontSize: 13.5,
                      ),
                    ),
                  ),
                ],
              ),
            ),
          ),
        ],
      ),
    );
  }
}
