import { AuditLogPage } from '@/pages/AuditLogPage'
import { createBrowserRouter, Navigate } from 'react-router'
import { AppLayout } from './layout/AppLayout'
import { AdmissionPage } from '@/pages/AdmissionPage'
import { CollectionsPage } from '@/pages/CollectionsPage'
import { DueReportPage } from '@/pages/DueReportPage'
import { NotFoundPage } from '@/pages/NotFoundPage'
import { ReceiptPage } from '@/pages/ReceiptPage'
import { SetupPage } from '@/pages/SetupPage'
import { StudentDetailPage } from '@/pages/StudentDetailPage'
import { StudentsPage } from '@/pages/StudentsPage'

export const router = createBrowserRouter([
  {
    element: <AppLayout />,
    children: [
      { index: true, element: <Navigate to="/students" replace /> },
      { path: 'setup', element: <SetupPage /> },
      { path: 'admission', element: <AdmissionPage /> },
      { path: 'students', element: <StudentsPage /> },
      { path: 'students/:studentId', element: <StudentDetailPage /> },
      { path: 'receipts/:paymentId', element: <ReceiptPage /> },
      { path: 'collections', element: <CollectionsPage /> },
      { path: 'due-report', element: <DueReportPage /> },
      { path: 'audit-log', element: <AuditLogPage /> },
      { path: '*', element: <NotFoundPage /> },
    ],
  },
])
