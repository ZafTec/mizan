import AdminFacts from "@/components/admin/AdminFacts";
import AdminPageHeader from "@/components/admin/AdminPageHeader";
import PriceBook from "@/components/admin/prices/PriceBook";
import PriceMatches from "@/components/admin/prices/PriceMatches";
import PriceRegions from "@/components/admin/prices/PriceRegions";
import PriceReports from "@/components/admin/prices/PriceReports";
import PriceSources from "@/components/admin/prices/PriceSources";
import PriceTabs from "@/components/admin/prices/PriceTabs";
import RegionPicker from "@/components/admin/prices/RegionPicker";
import StarterData from "@/components/admin/prices/StarterData";
import UnpricedFoods from "@/components/admin/prices/UnpricedFoods";
import { Pager, readPage } from "@/components/ui/data-table";
import {
  MATCH_STATUSES,
  PRICE_VIEWS,
  REPORT_STATUSES,
  type PriceOverview,
} from "@/lib/api/prices";
import {
  getPriceOverviewServer,
  listAdminPriceRegionsServer,
  listFoodPricesServer,
  listPriceAliasesServer,
  listPriceReportsServer,
  listPriceSourcesServer,
  listUnpricedFoodsServer,
} from "@/lib/api/prices.server";

export const dynamic = "force-dynamic";

export const metadata = {
  title: "Prices | Mizan admin",
  description: "Foods without a price, shop products, sources and reports",
};

type Params = Record<string, string | undefined>;
const PATH = "/admin/prices";

/**
 * /admin/prices (docs/PLANNING.md#prices): opens on the foods people plan with
 * that have no price, because that is what makes a plan's cost wrong. The
 * other views feed that one. `view`, `region`, `status`, `search` and `page`
 * live in the address, so the Needs you page and a connected app can link to
 * any of them.
 */
export default async function AdminPricesPage({
  searchParams,
}: {
  searchParams: Promise<Params>;
}) {
  const params = await searchParams;
  const view = PRICE_VIEWS.find((value) => value === params.view) ?? "missing";
  const overview = await getPriceOverviewServer();
  // Without a choice, the region most people see; a tie goes to the one with most to price.
  const region =
    overview.regions.find((item) => item.code === params.region) ??
    [...overview.regions]
      .filter((item) => item.enabled)
      .sort((a, b) => b.people - a.people || b.unpriced - a.unpriced)[0];

  return (
    <div
      className="flex flex-col gap-8 [&_h2]:text-[20px] [&_h2]:leading-[1.3] [&_h2]:font-semibold [&>header]:mb-0"
      data-testid="admin-prices-page"
    >
      <AdminPageHeader
        title="Prices"
        lead="What food costs in each region. Give the foods people plan with a price first."
      />
      <PriceTabs
        view={view}
        counts={{
          missing: region?.unpriced,
          match: overview.waitingProducts,
          reports: overview.openReports,
        }}
      />
      {view === "match" ? (
        <Matches params={params} />
      ) : view === "sources" ? (
        <Sources overview={overview} />
      ) : view === "reports" ? (
        <Reports params={params} />
      ) : !region ? (
        <p className="log-empty text-[14px] text-muted-foreground">
          No region is enabled. Add one under Sources.
        </p>
      ) : view === "book" ? (
        <Book params={params} region={region} overview={overview} />
      ) : (
        <Missing params={params} region={region} overview={overview} />
      )}
    </div>
  );
}

type RegionProps = {
  params: Params;
  region: PriceOverview["regions"][number];
  overview: PriceOverview;
};

async function Missing({ params, region, overview }: RegionProps) {
  const foods = await listUnpricedFoodsServer({
    regionCode: region.code,
    page: readPage(params),
    pageSize: 25,
  });
  return (
    <>
      <div className="flex flex-col gap-4">
        <RegionPicker
          regions={overview.regions}
          value={region.code}
          view="missing"
        />
        <AdminFacts
          facts={[
            { label: "Foods in use", value: region.foodsInUse },
            { label: "No price", value: region.unpriced },
            { label: "Only an estimate", value: region.estimateOnly },
          ]}
        />
      </div>
      {!overview.hasSharedFoods && <StarterData />}
      <section aria-label="Foods that need a price" className="-mt-4">
        <UnpricedFoods foods={foods.items} region={region} />
        {foods.totalPages > 1 && (
          <div className="mt-4">
            <Pager page={foods} pathname={PATH} searchParams={params} />
          </div>
        )}
      </section>
    </>
  );
}

async function Book({ params, region, overview }: RegionProps) {
  const prices = await listFoodPricesServer({
    regionCode: region.code,
    search: params.search,
    page: readPage(params),
    pageSize: 50,
  });
  return (
    <>
      <div>
        <PriceBook
          key={region.code}
          prices={prices.items}
          region={region}
          regions={overview.regions}
          search={params.search ?? ""}
        />
        {prices.totalPages > 1 && (
          <div className="mt-4">
            <Pager page={prices} pathname={PATH} searchParams={params} />
          </div>
        )}
      </div>
      <StarterData />
    </>
  );
}

async function Matches({ params }: { params: Params }) {
  const status =
    MATCH_STATUSES.find((value) => value === params.status) ?? "waiting";
  const aliases = await listPriceAliasesServer({
    status,
    search: params.search,
    page: readPage(params),
    pageSize: 50,
  });
  return (
    <div>
      <PriceMatches
        key={status}
        aliases={aliases.items}
        status={status}
        search={params.search ?? ""}
      />
      {aliases.totalPages > 1 && (
        <div className="mt-4">
          <Pager page={aliases} pathname={PATH} searchParams={params} />
        </div>
      )}
    </div>
  );
}

async function Sources({ overview }: { overview: PriceOverview }) {
  const [sources, regions] = await Promise.all([
    listPriceSourcesServer(),
    listAdminPriceRegionsServer(),
  ]);
  return (
    <>
      <PriceSources sources={sources} regions={regions} overview={overview} />
      <PriceRegions regions={regions} />
    </>
  );
}

async function Reports({ params }: { params: Params }) {
  const status =
    REPORT_STATUSES.find((value) => value === params.status) ?? "Open";
  const reports = await listPriceReportsServer(status);
  return <PriceReports reports={reports.items} status={status} />;
}
