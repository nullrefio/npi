# W5 source profiles (2026-10-11)

Output of `profile --Source=<name>` against the real files downloaded 2026-10-11. Unread columns are named, never read, so this holds no personal data.

## CmsPendingPhysician

```
Source:          CmsPendingPhysician
Rows:            4,679
Rejected:        0
Stage rows:             4,679  stage.pending_row
Columns read (rows with a value / longest / distinct):
  NPI                                       4,679  100.0%  longest   10  distinct >200
Columns in the file and never read (2): LAST_NAME, FIRST_NAME
```

## CmsPendingNonPhysician

```
Source:          CmsPendingNonPhysician
Rows:            7,592
Rejected:        0
Stage rows:             7,592  stage.pending_row
Columns read (rows with a value / longest / distinct):
  NPI                                       7,592  100.0%  longest   10  distinct >200
Columns in the file and never read (2): LAST_NAME, FIRST_NAME
```

## CmsRevalidationDue

```
Source:          CmsRevalidationDue
Rows:            2,961,444
Rejected:        0
Stage rows:           282,009  stage.revalidation_row
Columns read (rows with a value / longest / distinct):
  Enrollment ID                         2,961,444  100.0%  longest   15  distinct >200
  National Provider Identifier          2,961,404  100.0%  longest   10  distinct >200
  Revalidation Due Date                   282,034    9.5%  longest   10  distinct 38
            17,509  02/29/2024
             8,995  08/31/2025
             8,971  09/30/2025
             8,669  04/30/2024
             8,389  07/31/2025
             8,017  03/31/2024
             8,001  11/30/2026
             7,988  06/30/2025
             7,913  07/31/2023
             7,847  01/31/2027
             7,798  09/30/2023
             7,784  02/28/2027
             7,764  08/31/2024
             7,648  10/31/2025
             7,626  03/31/2027
             7,507  11/30/2023
             7,481  08/31/2023
             7,347  05/31/2024
             7,247  07/31/2026
             7,111  06/30/2024
             7,020  09/30/2026
             7,008  11/30/2025
             7,003  08/31/2026
             6,854  10/31/2024
             6,850  12/31/2023
             6,796  10/31/2023
             6,792  07/31/2024
             6,729  12/31/2026
             6,667  12/31/2025
             6,607  10/31/2026
             6,570  09/30/2024
             6,251  04/30/2026
             6,025  01/31/2024
             5,912  01/31/2026
             5,802  03/31/2026
             5,527  05/31/2026
             5,350  06/30/2026
             4,659  02/28/2026
Columns in the file and never read (10): First Name, Last Name, Organization Name, Enrollment State Code, Enrollment Type, Provider Type Text, Enrollment Specialty, Adjusted Due Date, Individual Total Reassign To, Receiv
Counter:         2,679,410  no_due_date
Counter:         25  no_npi
```

## CmsDmeSuppliers

```
Source:          CmsDmeSuppliers
Rows:            56,962
Rejected:        0
Stage rows:            56,962  stage.dme_supplier
Stage rows:           705,271  stage.dme_supplier_category
Columns read (rows with a value / longest / distinct):
  provider_id                              56,962  100.0%  longest    8  distinct >200
  acceptsassignement                       56,962  100.0%  longest    5  distinct 2
            29,202  True
            27,760  False
  participationbegindate                   56,962  100.0%  longest   10  distinct >200
  businessname                             56,962  100.0%  longest   70  distinct >200
  practicename                             56,962  100.0%  longest   35  distinct >200
  practiceaddress1                         56,962  100.0%  longest   51  distinct >200
  practicecity                             56,962  100.0%  longest   20  distinct >200
  practicestate                            56,962  100.0%  longest    2  distinct 55
  practicezip9code                         56,962  100.0%  longest    9  distinct >200
  telephonenumber                          56,962  100.0%  longest   16  distinct >200
  specialitieslist                         56,224   98.7%  longest  202  distinct >200
  supplieslist                             56,938  100.0%  longest 2627  distinct >200
  latitude                                 56,962  100.0%  longest   15  distinct >200
  longitude                                56,962  100.0%  longest   17  distinct >200
Columns in the file and never read (3): practiceaddress2, providertypelist, is_contracted_for_cba
Counter:         24  no_supplies
```
