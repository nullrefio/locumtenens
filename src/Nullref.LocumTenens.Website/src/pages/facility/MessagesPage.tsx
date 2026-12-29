import { MessagesPane } from '../../components/Messages'

export function FacilityMessagesPage() {
  return (
    <div className="container dash">
      <div className="section-head">
        <div>
          <h1 style={{ fontSize: 22 }}>Messages</h1>
          <p>Threads with the clinicians who applied to your postings.</p>
        </div>
      </div>
      <MessagesPane basePath="/facility/messages" linkClinicianProfiles />
    </div>
  )
}
