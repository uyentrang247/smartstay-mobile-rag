import 'package:flutter/material.dart';

import '../models/chat_models.dart';

class CitationPanel extends StatelessWidget {
  const CitationPanel({
    super.key,
    required this.turn,
  });

  final ChatTurn turn;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final cacheColor =
        turn.cacheHit ? const Color(0xFF0A7C59) : const Color(0xFF5D6B68);
    final cacheBg =
        turn.cacheHit ? const Color(0xFFE3F5EE) : const Color(0xFFEDF2F1);

    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        const SizedBox(height: 8),
        Wrap(
          spacing: 6,
          runSpacing: 4,
          children: [
            _MetaChip(
              icon: Icons.bolt_outlined,
              label: '${turn.latencyMs}ms',
              backgroundColor: const Color(0xFFEDF2F1),
              foregroundColor: const Color(0xFF28423D),
            ),
            _MetaChip(
              icon: turn.cacheHit
                  ? Icons.memory_outlined
                  : Icons.cloud_sync_outlined,
              label: turn.cacheHit ? 'Redis HIT' : 'Redis MISS',
              backgroundColor: cacheBg,
              foregroundColor: cacheColor,
            ),
            if (turn.provider.isNotEmpty)
              _MetaChip(
                icon: Icons.auto_awesome_outlined,
                label: turn.provider,
                backgroundColor: const Color(0xFFEAF2F8),
                foregroundColor: const Color(0xFF1E5673),
              ),
          ],
        ),
        if (turn.citations.isNotEmpty) ...[
          const SizedBox(height: 4),
          Material(
            type: MaterialType.transparency,
            child: Theme(
              data: theme.copyWith(dividerColor: Colors.transparent),
              child: ExpansionTile(
                tilePadding: EdgeInsets.zero,
                childrenPadding: const EdgeInsets.only(bottom: 4),
                dense: true,
                title: Text(
                  'Nguồn trích dẫn (${turn.citations.length})',
                  style: theme.textTheme.bodySmall?.copyWith(
                    fontWeight: FontWeight.w600,
                    color: theme.colorScheme.primary,
                  ),
                ),
                children: turn.citations
                    .map(
                      (c) => Container(
                        width: double.infinity,
                        margin: const EdgeInsets.only(bottom: 6),
                        padding: const EdgeInsets.all(10),
                        decoration: BoxDecoration(
                          color: const Color(0xFFF6FAF9),
                          borderRadius: BorderRadius.circular(10),
                          border: Border.all(color: const Color(0xFFDCE8E4)),
                        ),
                        child: Column(
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: [
                            Text(
                              '${c.documentTitle} (v${c.version})'
                              '${c.headingPath.isNotEmpty ? ' · ${c.headingPath}' : ''}',
                              style: theme.textTheme.labelMedium?.copyWith(
                                fontWeight: FontWeight.w700,
                              ),
                            ),
                            const SizedBox(height: 4),
                            Text(
                              c.excerpt,
                              style: theme.textTheme.bodySmall,
                            ),
                          ],
                        ),
                      ),
                    )
                    .toList(),
              ),
            ),
          ),
        ],
      ],
    );
  }
}

class _MetaChip extends StatelessWidget {
  const _MetaChip({
    required this.icon,
    required this.label,
    required this.backgroundColor,
    required this.foregroundColor,
  });

  final IconData icon;
  final String label;
  final Color backgroundColor;
  final Color foregroundColor;

  @override
  Widget build(BuildContext context) {
    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 3),
      decoration: BoxDecoration(
        color: backgroundColor,
        borderRadius: BorderRadius.circular(999),
      ),
      child: Row(
        mainAxisSize: MainAxisSize.min,
        children: [
          Icon(icon, size: 13, color: foregroundColor),
          const SizedBox(width: 4),
          Text(
            label,
            style: TextStyle(
              fontSize: 11,
              fontWeight: FontWeight.w600,
              color: foregroundColor,
            ),
          ),
        ],
      ),
    );
  }
}
