import 'package:go_router/go_router.dart';
import '../../features/auth/views/login_view.dart';
import '../../features/auth/views/profile_view.dart';
import '../../features/contracts/contract_routes.dart';
import '../../features/home/views/home_view.dart';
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
    ...contractRoutes,
  ],
);
