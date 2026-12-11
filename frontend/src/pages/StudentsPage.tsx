import { Link } from 'react-router'
import { StudentList } from '@/features/students/components/StudentList'
import { PageHeader } from '@/shared/ui/feedback'
import { Icon } from '@/shared/ui/Icon'

export function StudentsPage() {
  return (
    <>
      <PageHeader
        title="Student তালিকা"
        subtitle="Find a student by name or mobile, then open them to take a payment."
        actions={
          <Link className="btn btn-primary" to="/admission">
            <Icon name="userPlus" />
            <span className="bn">ভর্তি</span>
          </Link>
        }
      />
      <StudentList />
    </>
  )
}
