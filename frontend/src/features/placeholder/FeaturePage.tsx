import { Hammer } from 'lucide-react'
import { EmptyState } from '@/components/common/EmptyState'
import { PageHeader } from '@/components/common/PageHeader'

/** Shell for a feature whose implementation lands in a later phase. */
export function FeaturePage({ title, phase }: { title: string; phase: string }) {
  return (
    <>
      <PageHeader title={title} />
      <EmptyState icon={Hammer} title="Coming in a later phase" description={`${title} is scheduled for ${phase}.`} />
    </>
  )
}
