import 'package:go_router/go_router.dart';
import 'package:provider/provider.dart';
import '../../features/auth/views/login_view.dart';
import '../../features/auth/views/profile_view.dart';
import '../../features/billing/billing_routes.dart'; // <-- dòng 1 thêm mới
import '../../features/chat/repositories/chat_repository.dart';
import '../../features/chat/viewmodels/chat_viewmodel.dart';
import '../../features/chat/views/chat_view.dart';
import '../../features/contracts/contract_routes.dart';
import '../../features/home/views/home_view.dart';
import '../../features/knowledge/repositories/knowledge_repository.dart';
import '../../features/knowledge/viewmodels/knowledge_viewmodel.dart';
import '../../features/knowledge/views/knowledge_view.dart';
import '../../features/maintenance/maintenance_routes.dart';
import '../network/api_client.dart';
import '../services/file_picker_service.dart';
import '../services/voice_service.dart';
import '../session/session_store.dart';

GoRouter createAppRouter(SessionStore session) => GoRouter(
  initialLocation: '/',
  refreshListenable: session,
  redirect: (context, state) {
    if (!session.ready) return null;
    final path = state.matchedLocation;
    if (path == '/login' && session.isLoggedIn) return '/';
    if (path == '/profile' && !session.isLoggedIn) return '/login';
    return null;
  },
  routes: [
    GoRoute(path: '/', builder: (context, state) => const HomeView()),
    GoRoute(path: '/login', builder: (context, state) => const LoginView()),
    GoRoute(path: '/profile', builder: (context, state) => const ProfileView()),
    GoRoute(
      path: '/guest-chat',
      builder: (context, state) => ChangeNotifierProvider(
        create: (context) => ChatViewModel(
          HttpChatRepository(ApiClient(context.read<SessionStore>())),
          SpeechToTextVoiceService(),
          isGuestMode: true,
        ),
        child: const ChatView(),
      ),
    ),
    GoRoute(
      path: '/chat',
      redirect: (context, state) {
        final s = context.read<SessionStore>();
        if (!s.isLoggedIn) return '/login';
        return s.role == 'TENANT' && s.activeContract ? null : '/';
      },
      builder: (context, state) => ChangeNotifierProvider(
        create: (context) => ChatViewModel(
          HttpChatRepository(ApiClient(context.read<SessionStore>())),
          SpeechToTextVoiceService(),
        ),
        child: const ChatView(),
      ),
    ),
    GoRoute(
      path: '/knowledge',
      redirect: (context, state) {
        final s = context.read<SessionStore>();
        if (!s.isLoggedIn) return '/login';
        return s.role == 'LANDLORD' ? null : '/';
      },
      builder: (context, state) => ChangeNotifierProvider(
        create: (context) => KnowledgeViewModel(
          HttpKnowledgeRepository(ApiClient(context.read<SessionStore>())),
          PlatformKnowledgeFilePicker(),
        ),
        child: const KnowledgeView(),
      ),
    ),
    ...contractRoutes,
    ...maintenanceRoutes,
    ...billingRoutes, // <-- dòng 2 thêm mới
  ],
);