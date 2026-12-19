export type Langue = 'fr' | 'ar' | 'en';

export const LANGUES: { code: Langue; libelle: string; rtl: boolean }[] = [
  { code: 'fr', libelle: 'Français', rtl: false },
  { code: 'ar', libelle: 'العربية', rtl: true },
  { code: 'en', libelle: 'English', rtl: false },
];

const fr = {
  'app.titre': 'KD Business Suite',
  'menu.tableauBord': 'Tableau de bord',
  'menu.ventes': 'Ventes (POS)',
  'menu.stocks': 'Stocks',
  'menu.caisse': 'Clôture de caisse',
  'menu.validations': 'Validations',
  'menu.organisation': 'Organisation',
  'menu.audit': "Journal d'audit",
  'action.deconnexion': 'Déconnexion',
  'action.theme': 'Thème clair / sombre',
  'connexion.titre': 'Connexion',
  'connexion.aide': 'Environnement de développement : choisir un profil de démonstration.',
  'interdit.titre': 'Accès refusé',
  'interdit.texte': "Vous n'avez pas la permission d'ouvrir cette page.",
  'organisation.societes': 'Sociétés',
  'tableauBord.bienvenue': 'Bienvenue',
  'tableauBord.phase': 'Fondations en place (phase 2). Les écrans métier arrivent en phase 3.',
} as const;

export type CleTraduction = keyof typeof fr;

const ar: Record<CleTraduction, string> = {
  'app.titre': 'KD Business Suite',
  'menu.tableauBord': 'لوحة القيادة',
  'menu.ventes': 'المبيعات',
  'menu.stocks': 'المخزون',
  'menu.caisse': 'إغلاق الصندوق',
  'menu.validations': 'المصادقات',
  'menu.organisation': 'التنظيم',
  'menu.audit': 'سجل التدقيق',
  'action.deconnexion': 'تسجيل الخروج',
  'action.theme': 'الوضع الفاتح / الداكن',
  'connexion.titre': 'تسجيل الدخول',
  'connexion.aide': 'بيئة التطوير: اختر ملفًا تجريبيًا.',
  'interdit.titre': 'الوصول مرفوض',
  'interdit.texte': 'ليست لديك صلاحية فتح هذه الصفحة.',
  'organisation.societes': 'الشركات',
  'tableauBord.bienvenue': 'مرحبًا',
  'tableauBord.phase': 'الأسس جاهزة (المرحلة 2). الشاشات التجارية في المرحلة 3.',
};

const en: Record<CleTraduction, string> = {
  'app.titre': 'KD Business Suite',
  'menu.tableauBord': 'Dashboard',
  'menu.ventes': 'Sales (POS)',
  'menu.stocks': 'Inventory',
  'menu.caisse': 'Cash closing',
  'menu.validations': 'Approvals',
  'menu.organisation': 'Organization',
  'menu.audit': 'Audit log',
  'action.deconnexion': 'Sign out',
  'action.theme': 'Light / dark theme',
  'connexion.titre': 'Sign in',
  'connexion.aide': 'Development environment: pick a demo profile.',
  'interdit.titre': 'Access denied',
  'interdit.texte': 'You do not have permission to open this page.',
  'organisation.societes': 'Companies',
  'tableauBord.bienvenue': 'Welcome',
  'tableauBord.phase': 'Foundations ready (phase 2). Business screens come in phase 3.',
};

export const DICTIONNAIRES: Record<Langue, Record<CleTraduction, string>> = { fr, ar, en };
