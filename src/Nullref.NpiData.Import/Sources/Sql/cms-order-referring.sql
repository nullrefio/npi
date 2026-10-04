-- Replaces provider_order_referring as one snapshot (one row per provider; a repeated NPI is the union of its categories).
DELETE FROM public.provider_order_referring
--;
INSERT INTO public.provider_order_referring
    (id, provider_id, can_order_part_b, can_order_dme, can_order_home_health, can_order_power_mobility, can_order_hospice,
     created_by, created_timestamp, modified_by, modified_timestamp)
SELECT gen_random_uuid(), m.provider_id, bool_or(s.part_b), bool_or(s.dme), bool_or(s.home_health), bool_or(s.power_mobility), bool_or(s.hospice), @by, @now, @by, @now
FROM stage.order_referring_row s
JOIN npi_map m ON m.npi = s.npi
GROUP BY m.provider_id
