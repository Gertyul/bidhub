import type { RouteObject } from 'react-router';
import { CataloguePage } from '@/pages/catalogue/CataloguePage';
import { HomePage } from '@/pages/home/HomePage';
import { LotPage } from '@/pages/lot/LotPage';
import { NotFoundPage } from '@/pages/not-found/NotFoundPage';
import { CrashPage } from './CrashPage';
import { Layout } from './Layout';

export const routes: RouteObject[] = [
  {
    element: <Layout />,
    errorElement: <CrashPage />,
    children: [
      { index: true, element: <HomePage /> },
      { path: 'lots', element: <CataloguePage /> },
      { path: 'lots/:id', element: <LotPage /> },
      { path: '*', element: <NotFoundPage /> },
    ],
  },
];
