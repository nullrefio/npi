namespace Nullref.NpiData.RestApi.ServiceInstallers;

/// <summary>
/// Extra markup for the head of the Swagger UI page (<c>api/swagger</c>): a "Built by Nullref.io" link in the corner,
/// the same link the website footer has. It opens in a new tab (<c>target="_blank"</c> with <c>rel="noopener noreferrer"</c>),
/// so the documentation page is never replaced. The link is added to the body after load, outside the Swagger UI root,
/// so Swagger UI re-rendering cannot remove it. It does not touch the OpenAPI document, so the committed contract is unchanged.
/// </summary>
internal static class SwaggerPageBranding
{
    public const string NullrefUrl = "https://nullref.io";

    public const string HeadContent = """
        <style>
          .nullref-badge {
            position: fixed; right: 16px; bottom: 16px; z-index: 1000;
            padding: 8px 14px; border-radius: 999px;
            background: #0B0B1A; color: #5EEAD4; border: 1px solid #6252F0;
            font: 600 13px/1.2 system-ui, -apple-system, "Segoe UI", sans-serif;
            text-decoration: none; box-shadow: 0 2px 10px rgba(0, 0, 0, 0.35);
          }
          .nullref-badge:hover { background: #6252F0; color: #FFFFFF; }
          .nullref-badge:focus-visible { outline: 3px solid #5EEAD4; outline-offset: 2px; }
        </style>
        <script>
          document.addEventListener('DOMContentLoaded', function () {
            var link = document.createElement('a');
            link.className = 'nullref-badge';
            link.href = 'https://nullref.io';
            link.target = '_blank';
            link.rel = 'noopener noreferrer';
            link.textContent = 'Built by Nullref.io';
            link.setAttribute('aria-label', 'Built by Nullref.io (opens in a new tab)');
            document.body.appendChild(link);
          });
        </script>
        """;
}
