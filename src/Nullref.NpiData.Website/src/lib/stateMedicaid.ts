/**
 * The state Medicaid exclusion lists the importer knows (plan X4.2): where each state publishes its list, so a notice can send the reader to the state's own
 * page to verify. A state not in this table still shows its entry (the list name comes from the API); it just has no link.
 */
export const STATE_MEDICAID_LISTS: Record<string, { state: string; url: string }> = {
  AZ: { state: 'Arizona', url: 'https://azahcccs.gov/Fraud/Providers/StateExclusionList.html' },
  IA: { state: 'Iowa', url: 'https://hhs.iowa.gov/programs/welcome-iowa-medicaid/provider-services/excluded-individuals-and-entities' },
  MA: { state: 'Massachusetts', url: 'https://www.mass.gov/info-details/learn-about-suspended-or-excluded-masshealth-providers' },
  MD: { state: 'Maryland', url: 'https://health.maryland.gov/mmcp/provider/Pages/sanctioned_list.aspx' },
  NY: { state: 'New York', url: 'https://omig.ny.gov/medicaid-fraud/medicaid-exclusions' },
}
