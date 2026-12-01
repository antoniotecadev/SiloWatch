import { Alert, AlertDescription, AlertTitle } from "@/components/ui/alert";
import { ErroApi } from "@/lib/cliente";

export function podeManterDadosAnteriores(erro: unknown): boolean {
  return !(erro instanceof ErroApi) || erro.estado === 408 || erro.estado === 429 || erro.estado >= 500;
}

export function AvisoActualizacaoFalhada({ erro }: { erro: unknown }) {
  const detalhe = erro instanceof Error ? erro.message : String(erro);

  return (
    <Alert variant="destructive">
      <AlertTitle>Não foi possível actualizar os dados</AlertTitle>
      <AlertDescription>
        A mostrar os últimos dados recebidos, que podem estar desactualizados. {detalhe}
      </AlertDescription>
    </Alert>
  );
}
