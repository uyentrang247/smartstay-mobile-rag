String formatVnd(num amount, {String suffix = ' đ'}) {
  final intVal = amount.round();
  final isNegative = intVal < 0;
  final str = intVal.abs().toString();
  final buffer = StringBuffer();
  for (int i = 0; i < str.length; i++) {
    final reverseIndex = str.length - i;
    buffer.write(str[i]);
    if (reverseIndex > 1 && reverseIndex % 3 == 1) {
      buffer.write('.');
    }
  }
  return '${isNegative ? '-' : ''}${buffer.toString()}$suffix';
}
