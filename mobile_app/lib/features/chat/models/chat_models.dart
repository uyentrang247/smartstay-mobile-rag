class RagCitation {
  const RagCitation({
    required this.documentId,
    required this.documentTitle,
    required this.version,
    required this.headingPath,
    required this.excerpt,
    required this.score,
  });

  final int documentId;
  final String documentTitle;
  final int version;
  final String headingPath;
  final String excerpt;
  final double score;

  factory RagCitation.fromJson(Map<String, dynamic> json) => RagCitation(
        documentId: (json['documentId'] as num?)?.toInt() ?? 0,
        documentTitle: json['documentTitle'] as String? ?? '',
        version: (json['version'] as num?)?.toInt() ?? 1,
        headingPath: json['headingPath'] as String? ?? '',
        excerpt: json['excerpt'] as String? ?? '',
        score: (json['score'] as num?)?.toDouble() ?? 0,
      );
}

class ChatTurn {
  const ChatTurn({
    required this.id,
    required this.question,
    required this.answer,
    required this.provider,
    required this.latencyMs,
    required this.cacheHit,
    required this.isGrounded,
    required this.citations,
    required this.createdAt,
  });

  final int id;
  final String question;
  final String answer;
  final String provider;
  final int latencyMs;
  final bool cacheHit;
  final bool isGrounded;
  final List<RagCitation> citations;
  final DateTime createdAt;

  factory ChatTurn.fromHistoryJson(Map<String, dynamic> json) {
    final rawCitations = json['citations'] as List<dynamic>? ?? const [];
    return ChatTurn(
      id: (json['id'] as num?)?.toInt() ?? 0,
      question: json['question'] as String? ?? '',
      answer: json['answer'] as String? ?? '',
      provider: json['provider'] as String? ?? '',
      latencyMs: (json['latencyMs'] as num?)?.toInt() ?? 0,
      cacheHit: json['cacheHit'] as bool? ?? false,
      isGrounded: json['provider'] != 'NoMatch',
      citations: rawCitations
          .whereType<Map<String, dynamic>>()
          .map(RagCitation.fromJson)
          .toList(),
      createdAt: DateTime.tryParse(json['createdAt'] as String? ?? '') ??
          DateTime.now(),
    );
  }
}

class AskResponse {
  const AskResponse({
    required this.answer,
    required this.intent,
    required this.isGrounded,
    required this.cacheHit,
    required this.latencyMs,
    required this.provider,
    required this.policyVersion,
    required this.citations,
    required this.suggestedFollowUps,
  });

  final String answer;
  final String intent;
  final bool isGrounded;
  final bool cacheHit;
  final int latencyMs;
  final String provider;
  final String policyVersion;
  final List<RagCitation> citations;
  final List<String> suggestedFollowUps;

  factory AskResponse.fromJson(Map<String, dynamic> json) {
    final rawCitations = json['citations'] as List<dynamic>? ?? const [];
    final rawSuggestions =
        json['suggestedFollowUps'] as List<dynamic>? ?? const [];
    return AskResponse(
      answer: json['answer'] as String? ?? '',
      intent: json['intent'] as String? ?? 'PolicyQa',
      isGrounded: json['isGrounded'] as bool? ?? true,
      cacheHit: json['cacheHit'] as bool? ?? false,
      latencyMs: (json['latencyMs'] as num?)?.toInt() ?? 0,
      provider: json['provider'] as String? ?? '',
      policyVersion: json['policyVersion'] as String? ?? 'v0',
      citations: rawCitations
          .whereType<Map<String, dynamic>>()
          .map(RagCitation.fromJson)
          .toList(),
      suggestedFollowUps: rawSuggestions.whereType<String>().toList(),
    );
  }
}
