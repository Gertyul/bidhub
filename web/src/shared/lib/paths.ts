export const paths = {
  home: '/',
  startingSoon: '/#starting-soon',
  howItWorks: '/#how-it-works',
  lots: '/lots',
  search: '/lots#search',
  category: (key: string) => `/lots?category=${encodeURIComponent(key)}`,
  lot: (id: string) => `/lots/${encodeURIComponent(id)}`,
};
