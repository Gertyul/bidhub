import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { useState } from 'react';
import { createBrowserRouter } from 'react-router';
import { RouterProvider } from 'react-router/dom';
import { shouldRetry } from '@/shared/api/client';
import { routes } from './routes';

const freshMs = 30_000;

const createQueryClient = () =>
  new QueryClient({ defaultOptions: { queries: { staleTime: freshMs, retry: shouldRetry } } });

export function App() {
  const [queryClient] = useState(createQueryClient);
  const [router] = useState(() => createBrowserRouter(routes));

  return (
    <QueryClientProvider client={queryClient}>
      <RouterProvider router={router} />
    </QueryClientProvider>
  );
}
