class KnowledgeDocument {
  const KnowledgeDocument({
    required this.id,
    required this.landlordId,
    required this.title,
    required this.category,
    required this.sourceFileName,
    required this.chunkStrategy,
    required this.version,
    required this.status,
    required this.chunkCount,
    required this.createdAt,
  });

  final int id;
  final int landlordId;
  final String title;
  final String category;
  final String sourceFileName;
  final String chunkStrategy;
  final int version;
  final String status;
  final int chunkCount;
  final DateTime createdAt;

  bool get isActive => status.toUpperCase() == 'ACTIVE';

  factory KnowledgeDocument.fromJson(Map<String, dynamic> json) =>
      KnowledgeDocument(
        id: (json['id'] as num?)?.toInt() ?? 0,
        landlordId: (json['landlordId'] as num?)?.toInt() ?? 0,
        title: json['title'] as String? ?? '',
        category: json['category'] as String? ?? 'NOI_QUY',
        sourceFileName: json['sourceFileName'] as String? ?? '',
        chunkStrategy: json['chunkStrategy'] as String? ?? 'StructureAware',
        version: (json['version'] as num?)?.toInt() ?? 1,
        status: json['status'] as String? ?? 'ACTIVE',
        chunkCount: (json['chunkCount'] as num?)?.toInt() ?? 0,
        createdAt: DateTime.tryParse(json['createdAt'] as String? ?? '') ??
            DateTime.now(),
      );
}

class KnowledgeStats {
  const KnowledgeStats({
    required this.activeDocuments,
    required this.archivedDocuments,
    required this.activeChunks,
    required this.embeddedChunks,
    required this.configuredEmbeddingModel,
  });

  final int activeDocuments;
  final int archivedDocuments;
  final int activeChunks;
  final int embeddedChunks;
  final String configuredEmbeddingModel;

  factory KnowledgeStats.fromJson(Map<String, dynamic> json) => KnowledgeStats(
        activeDocuments: (json['activeDocuments'] as num?)?.toInt() ?? 0,
        archivedDocuments: (json['archivedDocuments'] as num?)?.toInt() ?? 0,
        activeChunks: (json['activeChunks'] as num?)?.toInt() ?? 0,
        embeddedChunks: (json['embeddedChunks'] as num?)?.toInt() ?? 0,
        configuredEmbeddingModel:
            json['configuredEmbeddingModel'] as String? ?? '',
      );
}

class UnansweredQuestion {
  const UnansweredQuestion({
    required this.id,
    required this.question,
    required this.reason,
    required this.createdAt,
  });

  final int id;
  final String question;
  final String reason;
  final DateTime createdAt;

  factory UnansweredQuestion.fromJson(Map<String, dynamic> json) =>
      UnansweredQuestion(
        id: (json['id'] as num?)?.toInt() ?? 0,
        question: json['question'] as String? ?? '',
        reason: json['reason'] as String? ?? '',
        createdAt: DateTime.tryParse(json['createdAt'] as String? ?? '') ??
            DateTime.now(),
      );
}

class ChunkPreview {
  const ChunkPreview({
    required this.id,
    required this.chunkIndex,
    required this.headingPath,
    required this.content,
    required this.tokenEstimate,
    required this.embeddingModel,
    required this.embeddingDimension,
    required this.isActive,
  });

  final int id;
  final int chunkIndex;
  final String headingPath;
  final String content;
  final int tokenEstimate;
  final String embeddingModel;
  final int embeddingDimension;
  final bool isActive;

  factory ChunkPreview.fromJson(Map<String, dynamic> json) => ChunkPreview(
        id: (json['id'] as num?)?.toInt() ?? 0,
        chunkIndex: (json['chunkIndex'] as num?)?.toInt() ?? 0,
        headingPath: json['headingPath'] as String? ?? '',
        content: json['content'] as String? ?? '',
        tokenEstimate: (json['tokenEstimate'] as num?)?.toInt() ?? 0,
        embeddingModel: json['embeddingModel'] as String? ?? '',
        embeddingDimension: (json['embeddingDimension'] as num?)?.toInt() ?? 0,
        isActive: json['isActive'] as bool? ?? true,
      );
}

class KnowledgeDocumentDetail {
  const KnowledgeDocumentDetail({
    required this.id,
    required this.title,
    required this.category,
    required this.sourceFileName,
    required this.chunkStrategy,
    required this.version,
    required this.status,
    required this.rawContent,
    required this.chunkCount,
    required this.createdAt,
    required this.chunks,
  });

  final int id;
  final String title;
  final String category;
  final String sourceFileName;
  final String chunkStrategy;
  final int version;
  final String status;
  final String rawContent;
  final int chunkCount;
  final DateTime createdAt;
  final List<ChunkPreview> chunks;

  factory KnowledgeDocumentDetail.fromJson(Map<String, dynamic> json) {
    final rawChunks = json['chunks'] as List<dynamic>? ?? const [];
    return KnowledgeDocumentDetail(
      id: (json['id'] as num?)?.toInt() ?? 0,
      title: json['title'] as String? ?? '',
      category: json['category'] as String? ?? '',
      sourceFileName: json['sourceFileName'] as String? ?? '',
      chunkStrategy: json['chunkStrategy'] as String? ?? '',
      version: (json['version'] as num?)?.toInt() ?? 1,
      status: json['status'] as String? ?? 'ACTIVE',
      rawContent: json['rawContent'] as String? ?? '',
      chunkCount: (json['chunkCount'] as num?)?.toInt() ?? 0,
      createdAt: DateTime.tryParse(json['createdAt'] as String? ?? '') ??
          DateTime.now(),
      chunks: rawChunks
          .whereType<Map<String, dynamic>>()
          .map(ChunkPreview.fromJson)
          .toList(),
    );
  }
}
